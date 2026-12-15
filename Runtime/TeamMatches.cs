using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using Newtonsoft.Json;
using UnityEngine.Scripting;

namespace ChessPubApi
{
    /// <summary>Details of a Daily club match. A match can be in registration, underway or finished.</summary>
    [Preserve]
    public sealed class TeamMatch
    {
        /// <summary>Public API resource for the match.</summary>
        [Preserve, JsonProperty("@id")]
        public string IdUrl { get; private set; }

        /// <summary>Published name of the match.</summary>
        [Preserve, JsonProperty("name", Required = Required.Always)]
        public string Name { get; private set; }

        /// <summary>Public match page on Chess.com.</summary>
        [Preserve, JsonProperty("url")]
        public string Url { get; private set; }

        /// <summary>Match description, if provided. Treat it as untrusted text when displaying it.</summary>
        [Preserve, JsonProperty("description")]
        public string Description { get; private set; }

        /// <summary>Scheduled or actual start in Unix seconds.</summary>
        [Preserve, JsonProperty("start_time")]
        public long? StartTime { get; private set; }

        /// <summary>Completion time in Unix seconds, when known.</summary>
        [Preserve, JsonProperty("end_time")]
        public long? EndTime { get; private set; }

        /// <summary>Current match stage from the server.</summary>
        [Preserve, JsonProperty("status")]
        public string Status { get; private set; }

        /// <summary>Number of boards when assigned.</summary>
        [Preserve, JsonProperty("boards")]
        public int? Boards { get; private set; }

        /// <summary>Rules and registration criteria.</summary>
        [Preserve, JsonProperty("settings")]
        public TeamMatchSettings Settings { get; private set; }

        /// <summary>The two clubs participating in this match.</summary>
        [Preserve, JsonProperty("teams", Required = Required.Always)]
        public MatchTeams Teams { get; private set; }
    }

    /// <summary>Match rules and eligibility fields. Some restrictions only appear during registration.</summary>
    [Preserve]
    public sealed class TeamMatchSettings
    {
        /// <summary>Chess variant used on the boards.</summary>
        [Preserve, JsonProperty("rules")]
        public string Rules { get; private set; }

        /// <summary>Published speed classification.</summary>
        [Preserve, JsonProperty("time_class")]
        public string TimeClass { get; private set; }

        /// <summary>Per-game PGN time-control value.</summary>
        [Preserve, JsonProperty("time_control")]
        public string TimeControl { get; private set; }

        /// <summary>Optional starting position for a themed match.</summary>
        [Preserve, JsonProperty("initial_setup")]
        public string InitialSetup { get; private set; }

        /// <summary>Minimum players per club.</summary>
        [Preserve, JsonProperty("min_team_players")]
        public int? MinTeamPlayers { get; private set; }

        /// <summary>Maximum players per club.</summary>
        [Preserve, JsonProperty("max_team_players")]
        public int? MaxTeamPlayers { get; private set; }

        /// <summary>Minimum prior games required for participation.</summary>
        [Preserve, JsonProperty("min_required_games")]
        public int? MinRequiredGames { get; private set; }

        /// <summary>Lower admission rating limit.</summary>
        [Preserve, JsonProperty("min_rating")]
        public int? MinRating { get; private set; }

        /// <summary>Upper admission rating limit.</summary>
        [Preserve, JsonProperty("max_rating")]
        public int? MaxRating { get; private set; }

        /// <summary>Whether the service automatically starts the match.</summary>
        [Preserve, JsonProperty("autostart")]
        public bool? AutoStart { get; private set; }
    }

    /// <summary>Team numbers preserve the server's ordering and do not indicate piece color.</summary>
    [Preserve]
    public sealed class MatchTeams
    {
        /// <summary>First club as listed by the service.</summary>
        [Preserve, JsonProperty("team1", Required = Required.Always)]
        public MatchTeam Team1 { get; private set; }

        /// <summary>Second club as listed by the service.</summary>
        [Preserve, JsonProperty("team2", Required = Required.Always)]
        public MatchTeam Team2 { get; private set; }
    }

    /// <summary>One club's roster and score at this stage of a match.</summary>
    [Preserve]
    public sealed class MatchTeam
    {
        /// <summary>API URL of this team's club.</summary>
        [Preserve, JsonProperty("@id")]
        public string IdUrl { get; private set; }

        /// <summary>Public club page.</summary>
        [Preserve, JsonProperty("url")]
        public string Url { get; private set; }

        /// <summary>Club display name.</summary>
        [Preserve, JsonProperty("name", Required = Required.Always)]
        public string Name { get; private set; }

        /// <summary>Published team points, including halves and any adjustments.</summary>
        [Preserve, JsonProperty("score")]
        public double? Score { get; private set; }

        /// <summary>Match result from this team's perspective, if available.</summary>
        [Preserve, JsonProperty("result")]
        public string Result { get; private set; }

        /// <summary>Registered players or active board assignments.</summary>
        [Preserve, JsonProperty("players")]
        public MatchPlayer[] Players { get; private set; } = Array.Empty<MatchPlayer>();

        /// <summary>Usernames listed as removed from this team by the service.</summary>
        [Preserve, JsonProperty("fair_play_removals")]
        public string[] FairPlayRemovals { get; private set; } = Array.Empty<string>();

        [Preserve, OnDeserialized]
        void Validate(StreamingContext context)
        {
            CollectionItems.Check(Players, nameof(Players));
            CollectionItems.Check(FairPlayRemovals, nameof(FairPlayRemovals));
        }
    }

    /// <summary>Registration statistics and eventual board results for a team participant.</summary>
    [Preserve]
    public sealed class MatchPlayer
    {
        /// <summary>Name of the player representing the club.</summary>
        [Preserve, JsonProperty("username", Required = Required.Always)]
        public string Username { get; private set; }

        /// <summary>Public board resource link, if assigned.</summary>
        [Preserve, JsonProperty("board")]
        public string BoardUrl { get; private set; }

        /// <summary>Link to current player statistics. The linked data can change after the match.</summary>
        [Preserve, JsonProperty("stats")]
        public string StatsUrl { get; private set; }

        /// <summary>Published player status.</summary>
        [Preserve, JsonProperty("status")]
        public string Status { get; private set; }

        /// <summary>Rating if reported at registration.</summary>
        [Preserve, JsonProperty("rating")]
        public int? Rating { get; private set; }

        /// <summary>Glicko rating deviation, if supplied.</summary>
        [Preserve, JsonProperty("rd")]
        public double? RatingDeviation { get; private set; }

        /// <summary>Timeout percentage published during registration.</summary>
        [Preserve, JsonProperty("timeout_percent")]
        public double? TimeoutPercent { get; private set; }

        /// <summary>Result code from the game played as White, when finished.</summary>
        [Preserve, JsonProperty("played_as_white")]
        public string PlayedAsWhite { get; private set; }

        /// <summary>Result code from the game played as Black, when finished.</summary>
        [Preserve, JsonProperty("played_as_black")]
        public string PlayedAsBlack { get; private set; }
    }

    /// <summary>Games and scores for one numbered board in a Daily team match.</summary>
    [Preserve]
    public sealed class TeamMatchBoard
    {
        /// <summary>Published totals keyed by username. Missing scores are unknown, not zero.</summary>
        [Preserve, JsonProperty("board_scores")]
        public Dictionary<string, double> BoardScores { get; private set; }

        /// <summary>Games on this board. A player's color can differ between games.</summary>
        [Preserve, JsonProperty("games", Required = Required.Always)]
        public GameDetails[] Games { get; private set; }

        [Preserve, OnDeserialized]
        void Validate(StreamingContext context)
        {
            CollectionItems.Check(Games, nameof(Games));
        }
    }
}
