using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;

[assembly: InternalsVisibleTo("ChessPubApi.Tests")]

namespace ChessPubApi
{
    /// <summary>Reads public Chess.com games, profiles, clubs, competitions, countries and puzzles from Unity.</summary>
    /// <remarks>
    /// Start calls on Unity's main thread. Await each task so Unity can process network events.
    /// Reuse the client for local cache hits and conditional requests. All instances share
    /// one request slot and rate-limit cooldown. No request authenticates a user or submits a move.
    /// </remarks>
    /// <exception cref="ArgumentException">An endpoint parameter is invalid.</exception>
    /// <exception cref="OperationCanceledException">The caller cancelled before the result was returned.</exception>
    /// <exception cref="PubApiException">The request failed, was rate limited or returned unexpected data.</exception>
    public sealed partial class ChessComClient
    {
        const string Root = "https://api.chess.com/pub/";
        // Chess.com advises serial access. Separate scenes and Editor windows may each
        // own a client, so the slot is shared even though each client's cache is private.
        static readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);
        // Rate limits can apply to the whole application, including other windows.
        // Only the code holding Gate reads or changes the shared deadline.
        internal sealed class Cooldown { internal DateTimeOffset Until; }
        static readonly Cooldown ServiceCooldown = new Cooldown();
        readonly Cooldown cooldown;
        readonly ResponseCache cache = new ResponseCache();
        readonly Func<DateTimeOffset> utcNow;
        readonly Func<string, Response, CancellationToken, Task<Response>> fetch;

        /// <summary>Creates a client using UnityWebRequest. Construction does not contact Chess.com.</summary>
        public ChessComClient() : this(PubApiTransport.GetAsync, cooldown: ServiceCooldown) { }

        // Tests substitute a transport here. They exercise the same paths, parser, cache
        // and error handling as a real request without depending on a live player account.
        internal ChessComClient(Func<string, Response, CancellationToken, Task<Response>> fetch,
            Func<DateTimeOffset> utcNow = null, Cooldown cooldown = null)
        {
            this.fetch = fetch;
            this.utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
            this.cooldown = cooldown ?? new Cooldown();
        }

        /// <summary>Fetches the public profile associated with a username.</summary>
        /// <param name="username">Public username. Leading and trailing whitespace and case are ignored.</param>
        /// <param name="token">Cancels a queued or active request.</param>
        /// <returns>The profile with the server's display casing. Optional fields may be null.</returns>
        public Task<PlayerProfile> GetProfileAsync(string username, CancellationToken token = default) =>
            ReadAsync(Player(username), Decode<PlayerProfile>, token);

        /// <summary>Fetches online ratings, game records, FIDE, tactics and Puzzle Rush in one request.</summary>
        /// <param name="username">Public username. Leading and trailing whitespace and case are ignored.</param>
        /// <param name="token">Cancels a queued or active request.</param>
        /// <returns>Published statistics. Check each category and its optional entries before reading a value.</returns>
        public Task<PlayerStats> GetStatsAsync(string username, CancellationToken token = default) =>
            ReadAsync(Player(username) + "/stats", Decode<PlayerStats>, token);

        /// <summary>Lists the months containing completed games without downloading the games.</summary>
        /// <param name="username">Public username. Leading and trailing whitespace and case are ignored.</param>
        /// <param name="token">Cancels a queued or active request.</param>
        /// <returns>Months in source order, oldest first. An empty array means there are no archives.</returns>
        public Task<ArchiveMonth[]> GetArchivesAsync(string username, CancellationToken token = default) =>
            ReadAsync(Player(username) + "/games/archives",
                body => Array.ConvertAll(Decode<ArchiveIndex>(body).Archives, ArchiveMonth.Parse), token);

        /// <summary>Downloads all games that finished during the requested month.</summary>
        /// <param name="username">Public username. Leading and trailing whitespace and case are ignored.</param>
        /// <param name="year">Archive year, for example 2024.</param>
        /// <param name="month">Calendar month from 1 to 12.</param>
        /// <param name="token">Cancels a queued or active request.</param>
        /// <returns>Completed games, including variants. Check each game's Rules before interpreting the PGN or FEN.</returns>
        public Task<ArchivedGame[]> GetGamesAsync(string username, int year, int month, CancellationToken token = default) =>
            ReadAsync(MonthPath(username, year, month), body =>
            {
                var games = Decode<GameList>(body).Games;
                if (Array.Exists(games, game => game == null))
                    throw new JsonSerializationException("Missing game.");
                return games;
            }, token);

        /// <summary>Downloads the multi-game PGN for one month as text.</summary>
        /// <param name="username">Public username. Leading and trailing whitespace and case are ignored.</param>
        /// <param name="year">Archive year, for example 2024.</param>
        /// <param name="month">Calendar month from 1 to 12.</param>
        /// <param name="token">Cancels a queued or active request.</param>
        /// <returns>The original text including headers and line breaks. An empty month can return empty text.</returns>
        public Task<string> GetPgnAsync(string username, int year, int month, CancellationToken token = default) =>
            ReadAsync(MonthPath(username, year, month) + "/pgn", ReadPgn, token);

        /// <summary>Fetches the current published daily puzzle.</summary>
        /// <param name="token">Cancels a queued or active request.</param>
        /// <returns>A position and source URL. Give visible credit and link to the source when publishing the puzzle.</returns>
        public Task<Puzzle> GetDailyPuzzleAsync(CancellationToken token = default) =>
            ReadAsync("puzzle", Decode<Puzzle>, token);

        /// <summary>Requests a past daily puzzle. Server caching can repeat a recent result.</summary>
        /// <param name="token">Cancels a queued or active request.</param>
        /// <returns>A puzzle with a source URL to link to when giving Chess.com credit.</returns>
        public Task<Puzzle> GetRandomPuzzleAsync(CancellationToken token = default) =>
            ReadAsync("puzzle/random", Decode<Puzzle>, token);

        static string Player(string username)
        {
            // Accept a single path segment. Reject URL separators, percent escapes and
            // query strings before the request can enter the shared queue.
            var name = username?.Trim();
            if (string.IsNullOrEmpty(name) || !Regex.IsMatch(name, @"\A[a-zA-Z0-9_-]+\z"))
                throw new ArgumentException("Enter a username using letters, digits, hyphens or underscores.", nameof(username));
            return "player/" + name.ToLowerInvariant();
        }

        static string MonthPath(string username, int year, int month) =>
            Player(username) + "/games/" + new ArchiveMonth(year, month);

        static string ReadPgn(string body)
        {
            // An empty month is valid. Do not pass an HTML error page to a PGN importer.
            foreach (char c in body)
            {
                if (char.IsWhiteSpace(c) || c == '\uFEFF') continue;
                if (c != '[') throw new PubApiException("Expected a monthly PGN archive.", 200);
                break;
            }
            return body;
        }

        static T Decode<T>(string body) where T : class
        {
            // Isolate remote JSON from any project-wide JsonConvert.DefaultSettings.
            var serializer = new JsonSerializer { CheckAdditionalContent = true, DateParseHandling = DateParseHandling.None };
            using var reader = new JsonTextReader(new StringReader(body)) { MaxDepth = 32 };
            return serializer.Deserialize<T>(reader) ?? throw new JsonSerializationException("Empty response.");
        }

        // All endpoints use this pipeline. The decoder varies because the monthly PGN
        // is plain text while the other endpoints wrap their records in different JSON shapes.
        async Task<T> ReadAsync<T>(string path, Func<string, T> parse, CancellationToken token)
        {
            // A cancelled waiter owns no slot. Enter the try/finally only after acquisition.
            await Gate.WaitAsync(token);
            try
            {
                token.ThrowIfCancellationRequested();
                // Fresh reads are local and can still succeed during a 429 cooldown.
                // Decode each time so a caller cannot change a later caller's array.
                var sent = utcNow();
                var cached = cache.Find(path, sent, out bool fresh);
                if (fresh) return parse(cached.Body);
                if (cooldown.Until > sent)
                    throw new PubApiException("Chess.com requested a pause.", 429, cooldown.Until - sent);

                // A body cached only by max-age cannot validate a later 304.
                if (cached != null && !cached.HasValidator) cached = null;
                var response = await fetch(Root + path, cached, token);
                var received = utcNow();
                token.ThrowIfCancellationRequested();
                // A 304 has no representation of its own. Carry forward any missing
                // validators and cache directives, but use the new response's Age and Date.
                if (response.Status == 304 && cached != null)
                {
                    response.Status = 200;
                    response.Body = cached.Body;
                    response.ETag ??= cached.ETag;
                    response.LastModified ??= cached.LastModified;
                    response.CacheControl ??= cached.CacheControl;
                }
                if (response.Status != 200)
                {
                    if (response.Status == 404 || response.Status == 410) cache.Remove(path);
                    var delay = PubApiTransport.ParseRetryAfter(response.RetryAfter, received);
                    if (response.Status == 429)
                    {
                        delay ??= TimeSpan.FromMinutes(1);
                        cooldown.Until = received + delay.Value;
                    }
                    throw new PubApiException($"Chess.com returned HTTP {response.Status}.", response.Status, delay);
                }

                if (response.Body == null) throw new PubApiException("Missing PubAPI response body.", 200);
                // Only cache a body after decoding succeeds. A malformed success response
                // must never become the body used by subsequent conditional requests.
                T result = parse(response.Body);

                cache.Store(path, response, sent, received);
                return result;
            }
            // On some Unity runtimes Newtonsoft invokes OnDeserialized via reflection.
            // Unwrap only validation failures, leaving unrelated exceptions untouched.
            // Callers receive the same error type for a null list item as for bad JSON.
            catch (TargetInvocationException error) when (error.InnerException is JsonException cause)
            {
                throw new PubApiException("Unexpected JSON from the Chess.com PubAPI.", 200, inner: cause);
            }
            catch (JsonException error)
            {
                throw new PubApiException("Unexpected JSON from the Chess.com PubAPI.", 200, inner: error);
            }
            finally
            {
                // Network failures, parsing errors and cancellations must all unblock the queue.
                Gate.Release();
            }
        }
    }
}
