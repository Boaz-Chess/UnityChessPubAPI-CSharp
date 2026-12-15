using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace ChessPubApi.Tests
{
    /// <summary>
    /// Offline contract tests for the public client. All data is synthetic, so these
    /// tests can run without credentials, internet access or a stable live account.
    /// </summary>
    public class ChessComClientTests
    {
        const string Base = "https://api.chess.com/pub/";
        const string Profile = "{\"username\":\"Example\",\"player_id\":4000000000,\"unknown\":true}";

        // Assert the entire destination inside the fake transport. A test fails if
        // path formatting, username normalization or the API origin changes.
        static ChessComClient Fixture(string path, string body) =>
            new ChessComClient((url, cached, token) =>
            {
                Assert.That(url, Is.EqualTo(Base + path));
                return Task.FromResult(new Response { Status = 200, Body = body });
            });

        // Await the actual task so the exception keeps its original type. Blocking
        // with Wait or Result here could also stall the Unity Test Runner thread.
        static async Task<PubApiException> Failure(Task request)
        {
            try { await request; }
            catch (PubApiException error) { return error; }
            throw new AssertionException("Expected PubApiException.");
        }

        [TestCase(null)]
        [TestCase("   ")]
        [TestCase("../me")]
        [TestCase("user%2Fstats")]
        [TestCase("me?callback=test")]
        [TestCase("me#fragment")]
        public void RejectsInvalidNamesBeforeSending(string value)
        {
            var api = Fixture("", "");
            Assert.Throws<ArgumentException>(() => { _ = api.GetProfileAsync(value); });
        }

        [Test]
        public async Task ProfileUsesLowercasePathAndRetainsDisplayCase()
        {
            var api = Fixture("player/test-1_2", Profile);
            var profile = await api.GetProfileAsync(" Test-1_2 ");
            Assert.That(profile.Username, Is.EqualTo("Example"));
            Assert.That(profile.PlayerId, Is.EqualTo(4000000000L));
            Assert.That(profile.Title, Is.Null);
        }

        [Test]
        public async Task MissingRatingsStayAbsent()
        {
            var api = Fixture("player/test/stats",
                @"{""chess_rapid"":{""last"":{""rating"":1550},""record"":{""win"":12,""draw"":2,""loss"":9}}}");
            var stats = await api.GetStatsAsync("test");
            Assert.That(stats.Blitz, Is.Null);
            Assert.That(stats.Rapid.Best, Is.Null);
            Assert.That(stats.Rapid.Last.Rating, Is.EqualTo(1550));
            Assert.That(stats.Rapid.Record.Draws, Is.EqualTo(2));
        }

        [Test]
        public async Task MonthListExtractsOnlyCalendarValues()
        {
            var api = Fixture("player/test/games/archives",
                @"{""archives"":[""https://api.chess.com/pub/player/test/games/2024/02""]}");
            var month = (await api.GetArchivesAsync("test"))[0];
            Assert.That(month.Year, Is.EqualTo(2024));
            Assert.That(month.Month, Is.EqualTo(2));
            Assert.That(month.ToString(), Is.EqualTo("2024/02"));
        }

        [TestCase(2000, 0)]
        [TestCase(2000, 13)]
        [TestCase(-1, 1)]
        [TestCase(10000, 1)]
        public void RejectsInvalidArchiveDates(int year, int month)
        {
            var api = Fixture("", "");
            Assert.Throws<ArgumentOutOfRangeException>(() => { _ = api.GetGamesAsync("test", year, month); });
        }

        [Test]
        public async Task GamesRetainNotationAndVariant()
        {
            // Include a post-2038 Unix timestamp and a variant so accidental Int32
            // truncation and assumptions about standard chess fail this test.
            var api = Fixture("player/test/games/2024/02", @"{""games"":[{
                ""white"":{""username"":""test"",""rating"":1000,""result"":""win""},
                ""black"":{""username"":""guest"",""result"":""resigned""},
                ""rules"":""chess960"",""fen"":""position"",""pgn"":""1. e4 1-0"",""end_time"":2200000000}]}");
            var game = (await api.GetGamesAsync("test", 2024, 2))[0];
            Assert.That(game.Black.Result, Is.EqualTo("resigned"));
            Assert.That(game.White.Rating, Is.EqualTo(1000));
            Assert.That(game.EndTime, Is.EqualTo(2200000000L));
            Assert.That(game.Rules, Is.EqualTo("chess960"));
            Assert.That(game.Fen, Is.EqualTo("position"));
            Assert.That(game.Pgn, Is.EqualTo("1. e4 1-0"));
        }

        [Test]
        public async Task PgnPreservesTextAndLineBreaks()
        {
            const string pgn = "[Event \"Example\"]\r\n\r\n1. e4 e5 1/2-1/2\r\n";
            var api = Fixture("player/test/games/2024/02/pgn", pgn);
            Assert.That(await api.GetPgnAsync("test", 2024, 2), Is.EqualTo(pgn));
        }

        [Test]
        public async Task RejectsHtmlInsteadOfPgn()
        {
            var api = Fixture("player/test/games/2024/02/pgn", "<html>unavailable</html>");
            Assert.That((await Failure(api.GetPgnAsync("test", 2024, 2))).StatusCode, Is.EqualTo(200));
        }

        [Test]
        public void RetryAfterCanBeAnHttpDate()
        {
            var now = new DateTimeOffset(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);
            var date = now.AddSeconds(45).ToString("r");
            Assert.That(PubApiTransport.ParseRetryAfter(date, now), Is.EqualTo(TimeSpan.FromSeconds(45)));
        }

        [Test]
        public async Task PuzzlesExposeSourceForAttribution()
        {
            const string body = @"{""url"":""https://www.chess.com/example"",""fen"":""position""}";
            var daily = await Fixture("puzzle", body).GetDailyPuzzleAsync();
            var random = await Fixture("puzzle/random", body).GetRandomPuzzleAsync();
            Assert.That(daily.Url, Is.EqualTo("https://www.chess.com/example"));
            Assert.That(random.Fen, Is.EqualTo("position"));
        }

        [Test]
        public async Task EmptyArchivesAreValid()
        {
            var api = Fixture("player/test/games/archives", @"{""archives"":[]}");
            Assert.That(await api.GetArchivesAsync("test"), Is.Empty);
        }

        [TestCase("<html>unavailable</html>")]
        [TestCase("null")]
        [TestCase("{}")]
        [TestCase(@"{""archives"":[""https://example.com/2012/13""]}")]
        [TestCase(@"{""archives"":null}")]
        public async Task RejectsMalformedArchiveResponses(string body)
        {
            var api = Fixture("player/test/games/archives", body);
            var error = await Failure(api.GetArchivesAsync("test"));
            Assert.That(error.StatusCode, Is.EqualTo(200));
            Assert.That(error.InnerException, Is.Not.Null);
        }

        [Test]
        public async Task ValidatorsAreScopedToTheResource()
        {
            // Requests one and two differ only in casing and can share a validator.
            // Request three is for a different player and must start without one.
            int calls = 0;
            var api = new ChessComClient((url, cached, token) =>
            {
                ++calls;
                if (calls == 2)
                {
                    Assert.That(cached.ETag, Is.EqualTo("v1"));
                    return Task.FromResult(new Response { Status = 304 });
                }
                Assert.That(cached, Is.Null);
                return Task.FromResult(new Response { Status = 200, Body = Profile, ETag = "v1" });
            });
            await api.GetProfileAsync("example");
            Assert.That((await api.GetProfileAsync("EXAMPLE")).Username, Is.EqualTo("Example"));
            await api.GetProfileAsync("another");
            Assert.That(calls, Is.EqualTo(3));
        }

        [Test]
        public async Task NoStoreHonored()
        {
            var api = new ChessComClient((url, cached, token) =>
            {
                Assert.That(cached, Is.Null);
                return Task.FromResult(new Response { Status = 200, Body = Profile, ETag = "v1", CacheControl = "public, no-store, max-age=120" });
            });
            await api.GetProfileAsync("example");
            await api.GetProfileAsync("example");
        }

        [TestCase(404)]
        [TestCase(410)]
        [TestCase(500)]
        [TestCase(304)]
        public async Task ExposesHttpFailures(int status)
        {
            var api = new ChessComClient((url, cached, token) => Task.FromResult(new Response { Status = status }));
            Assert.That((await Failure(api.GetProfileAsync("test"))).StatusCode, Is.EqualTo(status));
        }

        [Test]
        public async Task RespectsRetryAfterWithoutAutomaticRetries()
        {
            int calls = 0;
            var api = new ChessComClient((url, cached, token) =>
            {
                ++calls;
                return Task.FromResult(new Response { Status = 429, RetryAfter = "75" });
            });
            var error = await Failure(api.GetStatsAsync("test"));
            Assert.That(error.RetryAfter, Is.EqualTo(TimeSpan.FromSeconds(75)));
            Assert.That((await Failure(api.GetProfileAsync("test"))).StatusCode, Is.EqualTo(429));
            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public async Task QueueSerializesClientsAndSkipsCancelledWaiters()
        {
            // Hold the first client in flight without sleeping. Queue two operations
            // from a second client and cancel just the first waiter. Releasing the
            // original response must let the surviving waiter make exactly one call.
            var first = new TaskCompletionSource<Response>();
            var slow = new ChessComClient((url, cached, token) => first.Task);
            int calls = 0;
            var fast = new ChessComClient((url, cached, token) =>
            {
                ++calls;
                return Task.FromResult(new Response { Status = 200, Body = Profile });
            });
            using var source = new CancellationTokenSource();
            var pending = slow.GetProfileAsync("test");
            var cancelled = fast.GetProfileAsync("test", source.Token);
            var queued = fast.GetProfileAsync("test");
            int before = calls;
            source.Cancel();
            first.SetResult(new Response { Status = 200, Body = Profile });
            await pending;
            await queued;
            try { await cancelled; Assert.Fail("Expected cancellation."); }
            catch (OperationCanceledException) { }
            Assert.That(before, Is.Zero);
            Assert.That(calls, Is.EqualTo(1));
        }
    }
}
