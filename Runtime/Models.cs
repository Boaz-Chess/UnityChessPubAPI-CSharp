using System;
using System.Globalization;
using Newtonsoft.Json;
using UnityEngine.Scripting;

namespace ChessPubApi
{
    // Keep JSON members and constructors available in stripped player builds.
    /// <summary>Public identity and activity fields. Looking up a profile does not prove account ownership.</summary>
    [Preserve]
    public sealed class PlayerProfile
    {
        /// <summary>Username with the capitalization returned by Chess.com.</summary>
        [Preserve, JsonProperty("username", Required = Required.Always)] public string Username { get; private set; }
        /// <summary>Numeric account identifier, if supplied. It can survive a username change.</summary>
        [Preserve, JsonProperty("player_id")] public long? PlayerId { get; private set; }
        /// <summary>Link to the player's public profile page.</summary>
        [Preserve, JsonProperty("url")] public string Url { get; private set; }
        /// <summary>Optional name the player has chosen to display.</summary>
        [Preserve, JsonProperty("name")] public string Name { get; private set; }
        /// <summary>Optional chess title abbreviation, such as GM.</summary>
        [Preserve, JsonProperty("title")] public string Title { get; private set; }
        /// <summary>Public avatar image URL, if present. No image is downloaded.</summary>
        [Preserve, JsonProperty("avatar")] public string Avatar { get; private set; }
        /// <summary>URL of the country resource in the API.</summary>
        [Preserve, JsonProperty("country")] public string Country { get; private set; }
        /// <summary>Account status as reported by Chess.com.</summary>
        [Preserve, JsonProperty("status")] public string Status { get; private set; }
        /// <summary>Registration time in Unix seconds.</summary>
        [Preserve, JsonProperty("joined")] public long? Joined { get; private set; }
        /// <summary>Last reported activity in Unix seconds. This is not a live presence indicator.</summary>
        [Preserve, JsonProperty("last_online")] public long? LastOnline { get; private set; }
        /// <summary>Number of followers reported by the profile.</summary>
        [Preserve, JsonProperty("followers")] public int? Followers { get; private set; }
        /// <summary>FIDE value returned by the profile endpoint, if present.</summary>
        /// <remarks>
        /// This field can be absent even when the stats endpoint supplies
        /// <see cref="PlayerStats.Fide"/>. The client keeps the responses independent.
        /// </remarks>
        [Preserve, JsonProperty("fide")] public int? Fide { get; private set; }
    }

    /// <summary>Published ratings, game records and puzzle statistics for one player.</summary>
    /// <remarks>
    /// Categories are independent. A player can have puzzle results without rated
    /// games. Omitted fields and explicit JSON nulls stay null, including in a
    /// partially populated category. Numeric zeroes are preserved as reported.
    /// </remarks>
    [Preserve]
    public sealed class PlayerStats
    {
        /// <summary>Standard rapid chess statistics.</summary>
        [Preserve, JsonProperty("chess_rapid")] public RatingStats Rapid { get; private set; }
        /// <summary>Standard blitz chess statistics.</summary>
        [Preserve, JsonProperty("chess_blitz")] public RatingStats Blitz { get; private set; }
        /// <summary>Standard bullet chess statistics.</summary>
        [Preserve, JsonProperty("chess_bullet")] public RatingStats Bullet { get; private set; }
        /// <summary>Correspondence chess statistics under standard rules.</summary>
        [Preserve, JsonProperty("chess_daily")] public RatingStats Daily { get; private set; }
        /// <summary>Correspondence chess statistics under Chess960 rules.</summary>
        [Preserve, JsonProperty("chess960_daily")] public RatingStats Daily960 { get; private set; }

        /// <summary>Raw FIDE rating field reported by Chess.com, separate from its online ratings.</summary>
        /// <remarks>
        /// A missing value is null. Chess.com can also return zero. Check for a
        /// positive value before displaying an established FIDE rating.
        /// </remarks>
        [Preserve, JsonProperty("fide")] public int? Fide { get; private set; }

        /// <summary>Published high and low puzzle ratings, if the tactics category is present.</summary>
        [Preserve, JsonProperty("tactics")] public TacticsStats Tactics { get; private set; }

        /// <summary>Daily and best Puzzle Rush results, if the category is present.</summary>
        /// <remarks>An empty object has no results. It does not imply a score of zero.</remarks>
        [Preserve, JsonProperty("puzzle_rush")] public PuzzleRushStats PuzzleRush { get; private set; }
    }

    /// <summary>Rating extremes from the player's tactics history.</summary>
    /// <remarks>
    /// Each entry carries a rating and an optional Unix timestamp. The two entries
    /// can be identical. Neither establishes the player's current puzzle rating.
    /// </remarks>
    [Preserve]
    public sealed class TacticsStats
    {
        /// <summary>Highest puzzle rating and when it was recorded, if supplied.</summary>
        [Preserve, JsonProperty("highest")] public RatingEntry Highest { get; private set; }

        /// <summary>Lowest puzzle rating and when it was recorded, if supplied.</summary>
        [Preserve, JsonProperty("lowest")] public RatingEntry Lowest { get; private set; }
    }

    /// <summary>Independent Puzzle Rush results published by the stats endpoint.</summary>
    [Preserve]
    public sealed class PuzzleRushStats
    {
        /// <summary>Result for the service's daily period. May be absent even when a best score exists.</summary>
        [Preserve, JsonProperty("daily")] public PuzzleRushResult Daily { get; private set; }

        /// <summary>Best result reported for this player. No result is inferred from the daily score.</summary>
        [Preserve, JsonProperty("best")] public PuzzleRushResult Best { get; private set; }
    }

    /// <summary>Counts attached to a single daily or best Puzzle Rush result.</summary>
    /// <remarks>
    /// The service can omit either count. For example, an absent attempt count
    /// must not be treated as zero when calculating a success rate.
    /// </remarks>
    [Preserve]
    public sealed class PuzzleRushResult
    {
        /// <summary>Number of puzzles attempted for this result, when reported.</summary>
        [Preserve, JsonProperty("total_attempts")] public int? TotalAttempts { get; private set; }

        /// <summary>Score for this result. A reported zero is distinct from a missing score.</summary>
        [Preserve, JsonProperty("score")] public int? Score { get; private set; }
    }

    /// <summary>Rating history and results for a single ruleset and time control.</summary>
    [Preserve]
    public sealed class RatingStats
    {
        /// <summary>Most recent published rating for this category.</summary>
        [Preserve, JsonProperty("last")] public RatingEntry Last { get; private set; }
        /// <summary>Best rating achieved in a win, if reported.</summary>
        [Preserve, JsonProperty("best")] public RatingEntry Best { get; private set; }
        /// <summary>Totals for wins, draws and losses when collected.</summary>
        [Preserve, JsonProperty("record")] public GameRecord Record { get; private set; }
    }

    /// <summary>A published rating at a point in time.</summary>
    [Preserve]
    public sealed class RatingEntry
    {
        /// <summary>Rating points. Null means the source omitted the rating.</summary>
        [Preserve, JsonProperty("rating")] public int? Rating { get; private set; }
        /// <summary>Time the rating was recorded, in Unix seconds. Can be absent for games or tactics.</summary>
        [Preserve, JsonProperty("date")] public long? Date { get; private set; }
        /// <summary>Game URL supplied for some best-rating entries.</summary>
        [Preserve, JsonProperty("game")] public string Game { get; private set; }
    }

    /// <summary>Game counts for a particular category. Missing counts default to zero.</summary>
    [Preserve]
    public sealed class GameRecord
    {
        /// <summary>Games won by the requested player.</summary>
        [Preserve, JsonProperty("win")] public int Wins { get; private set; }
        /// <summary>Games lost by the requested player.</summary>
        [Preserve, JsonProperty("loss")] public int Losses { get; private set; }
        /// <summary>Games drawn by the requested player.</summary>
        [Preserve, JsonProperty("draw")] public int Draws { get; private set; }
    }

    /// <summary>A calendar month containing finished games. Pass its year and month to an archive request.</summary>
    public readonly struct ArchiveMonth
    {
        /// <summary>Four-digit year in the archive path.</summary>
        public int Year { get; }
        /// <summary>Calendar month, with January represented by 1.</summary>
        public int Month { get; }

        /// <summary>Creates an archive date and checks its numeric bounds.</summary>
        /// <param name="year">Year from 1 to 9999.</param>
        /// <param name="month">Month from 1 to 12.</param>
        /// <exception cref="ArgumentOutOfRangeException">The year or month is outside its range.</exception>
        public ArchiveMonth(int year, int month)
        {
            if (year < 1 || year > 9999) throw new ArgumentOutOfRangeException(nameof(year));
            if (month < 1 || month > 12) throw new ArgumentOutOfRangeException(nameof(month));
            Year = year;
            Month = month;
        }

        /// <summary>Formats a URL suffix such as 2024/02 using invariant digits and a literal slash.</summary>
        public override string ToString() => FormattableString.Invariant($"{Year:0000}/{Month:00}");

        internal static ArchiveMonth Parse(string url)
        {
            // Extract only a calendar month. Never follow URLs supplied by a response.
            if (url == null || url.Length < 8 || url[url.Length - 8] != '/' ||
                !DateTime.TryParseExact(url.Substring(url.Length - 7), "yyyy'/'MM",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                throw new JsonSerializationException("Invalid archive month.");
            return new ArchiveMonth(date.Year, date.Month);
        }
    }

    /// <summary>One completed game from a monthly archive. The rules may differ from standard chess.</summary>
    [Preserve]
    public sealed class ArchivedGame
    {
        /// <summary>Public game page for this result.</summary>
        [Preserve, JsonProperty("url")] public string Url { get; private set; }
        /// <summary>The player who controlled the white pieces.</summary>
        [Preserve, JsonProperty("white", Required = Required.Always)] public GamePlayer White { get; private set; }
        /// <summary>The player who controlled the black pieces.</summary>
        [Preserve, JsonProperty("black", Required = Required.Always)] public GamePlayer Black { get; private set; }
        /// <summary>True when the game was rated.</summary>
        [Preserve, JsonProperty("rated")] public bool Rated { get; private set; }
        /// <summary>Category such as blitz, rapid or daily.</summary>
        [Preserve, JsonProperty("time_class")] public string TimeClass { get; private set; }
        /// <summary>Raw PGN time control. For example, 300+2 means five minutes plus two seconds per move.</summary>
        [Preserve, JsonProperty("time_control")] public string TimeControl { get; private set; }
        /// <summary>Ruleset identifier. Standard chess is chess and Fischer random is chess960.</summary>
        [Preserve, JsonProperty("rules")] public string Rules { get; private set; }
        /// <summary>Game completion time in Unix seconds, suitable for ordering results.</summary>
        [Preserve, JsonProperty("end_time", Required = Required.Always)] public long EndTime { get; private set; }
        /// <summary>Portable Game Notation text, including headers and the move record when available.</summary>
        [Preserve, JsonProperty("pgn")] public string Pgn { get; private set; }
        /// <summary>Final position in Forsyth–Edwards Notation. Do not use it as the starting position for replay.</summary>
        [Preserve, JsonProperty("fen")] public string Fen { get; private set; }
        /// <summary>Starting position when provided. Can be empty for a standard start.</summary>
        [Preserve, JsonProperty("initial_setup")] public string InitialSetup { get; private set; }
    }

    /// <summary>One side of a game. Active games may supply only a public profile URL.</summary>
    [Preserve]
    public sealed class GamePlayer
    {
        /// <summary>Published username or the final path segment when only a profile URL was supplied.</summary>
        [Preserve, JsonProperty("username")] public string Username { get; private set; }
        /// <summary>Public player resource. Reading the game does not fetch this URL.</summary>
        [Preserve, JsonProperty("@id")] public string ProfileUrl { get; private set; }
        /// <summary>Stable player identifier when the game includes a UUID.</summary>
        [Preserve, JsonProperty("uuid")] public string Uuid { get; private set; }
        /// <summary>Club URL when the game is played on behalf of a team.</summary>
        [Preserve, JsonProperty("team")] public string TeamUrl { get; private set; }
        /// <summary>Player's rating reported for this game, if available.</summary>
        [Preserve, JsonProperty("rating")] public int? Rating { get; private set; }
        /// <summary>Result from this side's perspective, such as win, resigned or stalemate.</summary>
        [Preserve, JsonProperty("result")] public string Result { get; private set; }

        // Preserve the original profile reference and extract a name for display.
        // Treat links as response data only. The client never follows them automatically.
        internal static GamePlayer FromProfile(string value)
        {
            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) ||
                uri.Segments.Length < 2)
                throw new JsonSerializationException("Expected a player profile URL.");
            var segments = uri.Segments;
            return new GamePlayer { ProfileUrl = value, Username = segments[segments.Length - 1].TrimEnd('/') };
        }
    }

    /// <summary>Published puzzle data. Display a visible Chess.com credit linked to the puzzle when sharing it.</summary>
    [Preserve]
    public sealed class Puzzle
    {
        /// <summary>Puzzle title as published.</summary>
        [Preserve, JsonProperty("title")] public string Title { get; private set; }
        /// <summary>Original puzzle page to use for attribution.</summary>
        [Preserve, JsonProperty("url", Required = Required.Always)] public string Url { get; private set; }
        /// <summary>Publication time in Unix seconds.</summary>
        [Preserve, JsonProperty("publish_time")] public long? PublishTime { get; private set; }
        /// <summary>Starting position for the puzzle, including the side to move.</summary>
        [Preserve, JsonProperty("fen", Required = Required.Always)] public string Fen { get; private set; }
        /// <summary>Puzzle notation that may contain the solution. Hide it while the player is solving.</summary>
        [Preserve, JsonProperty("pgn")] public string Pgn { get; private set; }
    }

    // Chess.com wraps each collection in a JSON object. Keep these wrappers private
    // to the assembly so consumers work with arrays and never need to follow raw links.
    [Preserve]
    internal sealed class ArchiveIndex
    {
        [Preserve, JsonProperty("archives", Required = Required.Always)] public string[] Archives { get; private set; }
    }

    [Preserve]
    internal sealed class GameList
    {
        [Preserve, JsonProperty("games", Required = Required.Always)] public ArchivedGame[] Games { get; private set; }
    }
}
