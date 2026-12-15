using System;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace ChessPubApi
{
    // These GETs use the same cache, cancellation, request queue and rate limits as
    // archive lookups. Each method reads a single resource. Links are never expanded.
    public sealed partial class ChessComClient
    {
        /// <summary>Fetches the player's current Daily games, including positions and deadlines.</summary>
        /// <param name="username">Public username, without a profile URL.</param>
        /// <param name="token">Cancels this lookup, including time spent in the request queue.</param>
        /// <returns>Daily game snapshots, possibly empty. Data can lag behind the actual moves.</returns>
        public Task<GameDetails[]> GetDailyGamesAsync(string username, CancellationToken token = default) =>
            ReadAsync(Player(username) + "/games", body => Decode<DailyGames>(body).Games, token);

        /// <summary>Lists Daily games where a player can act, including pending draw offers.</summary>
        /// <param name="username">Public username whose outstanding actions to look up.</param>
        /// <param name="token">Cancels the lookup.</param>
        /// <returns>Compact action records in server order. A draw offer can appear on the opponent's turn.</returns>
        public Task<DailyGameAction[]> GetGamesToMoveAsync(string username, CancellationToken token = default) =>
            ReadAsync(Player(username) + "/games/to-move", body => Decode<DailyActions>(body).Games, token);

        /// <summary>Fetches the player's public club memberships without loading each roster.</summary>
        /// <param name="username">Public username of the member.</param>
        /// <param name="token">Cancels the lookup.</param>
        /// <returns>Club links, join dates and published activity information.</returns>
        public Task<ClubMembership[]> GetPlayerClubsAsync(string username, CancellationToken token = default) =>
            ReadAsync(Player(username) + "/clubs", body => Decode<Memberships>(body).Clubs, token);

        /// <summary>Looks up tournament participation for one player.</summary>
        /// <param name="username">Public username of the participant.</param>
        /// <param name="token">Cancels the lookup.</param>
        /// <returns>Separate finished, in-progress and registered lists with results when available.</returns>
        public Task<PlayerTournaments> GetPlayerTournamentsAsync(string username, CancellationToken token = default) =>
            ReadAsync(Player(username) + "/tournaments", Decode<PlayerTournaments>, token);

        /// <summary>Lists the public usernames holding a particular chess title.</summary>
        /// <param name="title">GM, WGM, IM, WIM, FM, WFM, NM, WNM, CM or WCM, ignoring case.</param>
        /// <param name="token">Cancels the lookup.</param>
        /// <returns>Usernames in their published casing. Profiles are not downloaded.</returns>
        /// <exception cref="ArgumentException">The abbreviation is not in the documented title list.</exception>
        public Task<string[]> GetTitledPlayersAsync(string title, CancellationToken token = default)
        {
            string code = title?.Trim().ToUpperInvariant();
            if (code == null || !Regex.IsMatch(code, @"\AW?[GIFNC]M\z"))
                throw new ArgumentException("Expected a Chess.com title such as GM or WIM.", nameof(title));
            return ReadAsync("titled/" + code, body => Decode<TitledPlayers>(body).Players, token);
        }

        /// <summary>Reads a club profile including its published membership count and administrators.</summary>
        /// <param name="clubSlug">The club URL identifier, for example pro-chess-league-late-qualifier.</param>
        /// <param name="token">Cancels the lookup.</param>
        /// <returns>A profile whose numeric club ID is distinct from the slug used in requests.</returns>
        public Task<ClubProfile> GetClubAsync(string clubSlug, CancellationToken token = default) =>
            ReadAsync(ClubPath(clubSlug), Decode<ClubProfile>, token);

        /// <summary>Lists members grouped by recent activity in a club.</summary>
        /// <param name="clubSlug">Club URL identifier, without the domain or path prefix.</param>
        /// <param name="token">Cancels the lookup.</param>
        /// <returns>Weekly, monthly and all-time groups. Their contents can be delayed.</returns>
        public Task<ClubMembers> GetClubMembersAsync(string clubSlug, CancellationToken token = default) =>
            ReadAsync(ClubPath(clubSlug) + "/members", Decode<ClubMembers>, token);

        /// <summary>Reads an event's rules, roster and links to published rounds.</summary>
        /// <param name="tournamentSlug">Tournament URL identifier. Keep any leading hyphen.</param>
        /// <param name="token">Cancels the lookup.</param>
        /// <returns>Tournament details for its current stage of registration or play.</returns>
        public Task<TournamentInfo> GetTournamentAsync(string tournamentSlug, CancellationToken token = default) =>
            ReadAsync(TournamentPath(tournamentSlug), Decode<TournamentInfo>, token);

        /// <summary>Looks up the groups and participants for a tournament round.</summary>
        /// <param name="tournamentSlug">Tournament URL identifier.</param>
        /// <param name="round">One-based round number.</param>
        /// <param name="token">Cancels the lookup.</param>
        /// <returns>Published group links and advancement flags, where known.</returns>
        public Task<TournamentRound> GetTournamentRoundAsync(string tournamentSlug, int round,
            CancellationToken token = default) =>
            ReadAsync(RoundPath(tournamentSlug, round), Decode<TournamentRound>, token);

        /// <summary>Reads standings and games for a group within a tournament round.</summary>
        /// <param name="tournamentSlug">Tournament URL identifier.</param>
        /// <param name="round">One-based round number.</param>
        /// <param name="group">One-based group number within the specified round.</param>
        /// <param name="token">Cancels the lookup.</param>
        /// <returns>Group participants, scores and game snapshots, including games still in progress.</returns>
        public Task<TournamentGroup> GetTournamentGroupAsync(string tournamentSlug, int round, int group,
            CancellationToken token = default) =>
            ReadAsync(RoundPath(tournamentSlug, round) + "/" + Positive(group, nameof(group)),
                Decode<TournamentGroup>, token);

        /// <summary>Reads the details of a Daily team match between two clubs.</summary>
        /// <param name="matchId">Positive numeric match ID from the match URL.</param>
        /// <param name="token">Cancels the lookup.</param>
        /// <returns>Match settings, team rosters and published scores for the current match stage.</returns>
        public Task<TeamMatch> GetTeamMatchAsync(long matchId, CancellationToken token = default) =>
            ReadAsync(MatchPath(matchId), Decode<TeamMatch>, token);

        /// <summary>Reads a single board within a Daily team match.</summary>
        /// <param name="matchId">Positive numeric match ID.</param>
        /// <param name="board">One-based board number. A board can contain games with reversed colors.</param>
        /// <param name="token">Cancels the lookup.</param>
        /// <returns>Games and player scores keyed by username, including fractional points.</returns>
        public Task<TeamMatchBoard> GetTeamMatchBoardAsync(long matchId, int board, CancellationToken token = default) =>
            ReadAsync(MatchPath(matchId) + "/" + Positive(board, nameof(board)), Decode<TeamMatchBoard>, token);

        /// <summary>Resolves a country code to the public country profile.</summary>
        /// <param name="countryCode">Two-letter code such as DE, ignoring case.</param>
        /// <param name="token">Cancels the lookup.</param>
        /// <returns>The country name, code and public resource URL.</returns>
        public Task<CountryProfile> GetCountryAsync(string countryCode, CancellationToken token = default) =>
            ReadAsync(CountryPath(countryCode), Decode<CountryProfile>, token);

        /// <summary>Lists recently active players associated with a country.</summary>
        /// <param name="countryCode">Two-letter country code, ignoring case.</param>
        /// <param name="token">Cancels the lookup.</param>
        /// <returns>A potentially limited list and any coverage note supplied by Chess.com.</returns>
        public Task<CountryPlayers> GetCountryPlayersAsync(string countryCode, CancellationToken token = default) =>
            ReadAsync(CountryPath(countryCode) + "/players", Decode<CountryPlayers>, token);

        /// <summary>Lists the club resources associated with a country.</summary>
        /// <param name="countryCode">Two-letter country code, ignoring case.</param>
        /// <param name="token">Cancels the lookup.</param>
        /// <returns>Published club URLs. Request a club separately to read its full profile.</returns>
        public Task<string[]> GetCountryClubsAsync(string countryCode, CancellationToken token = default) =>
            ReadAsync(CountryPath(countryCode) + "/clubs", body => Decode<CountryClubs>(body).Clubs, token);

        // A slug is one path segment. Preserve case and leading hyphens, and encode
        // Unicode letters once. Never allow raw URLs, escapes, queries or traversal.
        static string Slug(string value, string parameter)
        {
            string slug = value?.Trim();
            if (string.IsNullOrEmpty(slug) || !Regex.IsMatch(slug, @"\A[\p{L}\p{M}\p{Nd}_-]+\z"))
                throw new ArgumentException("Expected one club or tournament URL identifier.", parameter);
            return Uri.EscapeDataString(slug);
        }

        static string ClubPath(string clubSlug) => "club/" + Slug(clubSlug, nameof(clubSlug));

        static string TournamentPath(string tournamentSlug) =>
            "tournament/" + Slug(tournamentSlug, nameof(tournamentSlug));

        static string RoundPath(string tournamentSlug, int round) =>
            TournamentPath(tournamentSlug) + "/" + Positive(round, nameof(round));

        static string MatchPath(long matchId) => "match/" + Positive(matchId, nameof(matchId));

        // URL numbers must use the same decimal digits on every device, regardless
        // of the current UI language. Zero is not a valid round, board or match.
        static string Positive(long number, string parameter)
        {
            if (number < 1) throw new ArgumentOutOfRangeException(parameter, "Expected a positive number.");
            return number.ToString(CultureInfo.InvariantCulture);
        }

        static string CountryPath(string countryCode)
        {
            string code = countryCode?.Trim();
            if (code == null || !Regex.IsMatch(code, @"\A[A-Za-z]{2}\z"))
                throw new ArgumentException("Expected a two-letter country code.", nameof(countryCode));
            return "country/" + code.ToUpperInvariant();
        }
    }
}
