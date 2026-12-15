using System;
using System.Runtime.Serialization;
using Newtonsoft.Json;
using UnityEngine.Scripting;

namespace ChessPubApi
{
    /// <summary>A single player's events, grouped by participation stage.</summary>
    [Preserve]
    public sealed class PlayerTournaments
    {
        /// <summary>Completed events, usually including results and placement.</summary>
        [Preserve, JsonProperty("finished", Required = Required.Always)]
        public TournamentEntry[] Finished { get; private set; }

        /// <summary>Events underway. A player may already have been eliminated.</summary>
        [Preserve, JsonProperty("in_progress", Required = Required.Always)]
        public TournamentEntry[] InProgress { get; private set; }

        /// <summary>Upcoming events with registrations or invitations.</summary>
        [Preserve, JsonProperty("registered", Required = Required.Always)]
        public TournamentEntry[] Registered { get; private set; }

        [Preserve, OnDeserialized]
        void Validate(StreamingContext context)
        {
            CollectionItems.Check(Finished, nameof(Finished));
            CollectionItems.Check(InProgress, nameof(InProgress));
            CollectionItems.Check(Registered, nameof(Registered));
        }
    }

    /// <summary>Participation in one event. Results are optional until the event has finished.</summary>
    [Preserve]
    public sealed class TournamentEntry
    {
        /// <summary>Tournament link supplied in the url field.</summary>
        [Preserve, JsonProperty("url", Required = Required.Always)]
        public string Url { get; private set; }

        /// <summary>Tournament identifier link supplied in the JSON-LD @id field.</summary>
        [Preserve, JsonProperty("@id")]
        public string IdUrl { get; private set; }

        /// <summary>Participant status in this event, such as invited, registered or eliminated.</summary>
        [Preserve, JsonProperty("status")]
        public string Status { get; private set; }

        /// <summary>Event format, if published.</summary>
        [Preserve, JsonProperty("type")]
        public string Type { get; private set; }

        /// <summary>Event time category, if known.</summary>
        [Preserve, JsonProperty("time_class")]
        public string TimeClass { get; private set; }

        /// <summary>Games won in the event.</summary>
        [Preserve, JsonProperty("wins")]
        public int? Wins { get; private set; }

        /// <summary>Games lost in the event.</summary>
        [Preserve, JsonProperty("losses")]
        public int? Losses { get; private set; }

        /// <summary>Games drawn in the event.</summary>
        [Preserve, JsonProperty("draws")]
        public int? Draws { get; private set; }

        /// <summary>Tournament points awarded to this player.</summary>
        [Preserve, JsonProperty("points_awarded")]
        public double? PointsAwarded { get; private set; }

        /// <summary>Final place, when available.</summary>
        [Preserve, JsonProperty("placement")]
        public int? Placement { get; private set; }

        /// <summary>Published field size for this event.</summary>
        [Preserve, JsonProperty("total_players")]
        public int? TotalPlayers { get; private set; }
    }

    /// <summary>Public tournament details. Round links can be empty before play begins.</summary>
    [Preserve]
    public sealed class TournamentInfo
    {
        /// <summary>Tournament's published name.</summary>
        [Preserve, JsonProperty("name", Required = Required.Always)]
        public string Name { get; private set; }

        /// <summary>Event page on Chess.com.</summary>
        [Preserve, JsonProperty("url")]
        public string Url { get; private set; }

        /// <summary>Description as supplied by the organizer. Treat it as untrusted display text.</summary>
        [Preserve, JsonProperty("description")]
        public string Description { get; private set; }

        /// <summary>Organizer username, when provided.</summary>
        [Preserve, JsonProperty("creator")]
        public string Creator { get; private set; }

        /// <summary>Current event stage, such as registration, in_progress or finished.</summary>
        [Preserve, JsonProperty("status")]
        public string Status { get; private set; }

        /// <summary>Start time in Unix seconds, if published.</summary>
        [Preserve, JsonProperty("start_time")]
        public long? StartTime { get; private set; }

        /// <summary>Completion time in Unix seconds. Usually absent while the event runs.</summary>
        [Preserve, JsonProperty("finish_time")]
        public long? FinishTime { get; private set; }

        /// <summary>Rules and format for the event, if published.</summary>
        [Preserve, JsonProperty("settings")]
        public TournamentSettings Settings { get; private set; }

        /// <summary>Participant roster with published statuses.</summary>
        [Preserve, JsonProperty("players")]
        public TournamentPlayer[] Players { get; private set; } = Array.Empty<TournamentPlayer>();

        /// <summary>Public endpoint URLs of the published rounds, in source order.</summary>
        [Preserve, JsonProperty("rounds")]
        public string[] Rounds { get; private set; } = Array.Empty<string>();

        [Preserve, OnDeserialized]
        void Validate(StreamingContext context)
        {
            CollectionItems.Check(Players, nameof(Players));
            CollectionItems.Check(Rounds, nameof(Rounds));
        }
    }

    /// <summary>Settings vary with event format. Null preserves the distinction between unknown and disabled.</summary>
    [Preserve]
    public sealed class TournamentSettings
    {
        /// <summary>Pairing or competition format, such as round_robin.</summary>
        [Preserve, JsonProperty("type")]
        public string Type { get; private set; }

        /// <summary>Chess variant used for the games.</summary>
        [Preserve, JsonProperty("rules")]
        public string Rules { get; private set; }

        /// <summary>Speed category used for ratings.</summary>
        [Preserve, JsonProperty("time_class")]
        public string TimeClass { get; private set; }

        /// <summary>Raw PGN time-control value.</summary>
        [Preserve, JsonProperty("time_control")]
        public string TimeControl { get; private set; }

        /// <summary>Whether the games affect ratings.</summary>
        [Preserve, JsonProperty("is_rated")]
        public bool? IsRated { get; private set; }

        /// <summary>Whether Chess.com marks this event as official.</summary>
        [Preserve, JsonProperty("is_official")]
        public bool? IsOfficial { get; private set; }

        /// <summary>Whether participation is restricted to invited players.</summary>
        [Preserve, JsonProperty("is_invite_only")]
        public bool? IsInviteOnly { get; private set; }

        /// <summary>Lower rating limit for registration.</summary>
        [Preserve, JsonProperty("min_rating")]
        public int? MinRating { get; private set; }

        /// <summary>Upper rating limit for registration.</summary>
        [Preserve, JsonProperty("max_rating")]
        public int? MaxRating { get; private set; }

        /// <summary>Requested number of players per opening group.</summary>
        [Preserve, JsonProperty("initial_group_size")]
        public int? InitialGroupSize { get; private set; }

        /// <summary>Number of advancing players per group.</summary>
        [Preserve, JsonProperty("user_advance_count")]
        public int? UserAdvanceCount { get; private set; }

        /// <summary>Whether tiebreak scores determine advancement.</summary>
        [Preserve, JsonProperty("use_tiebreak")]
        public bool? UseTiebreak { get; private set; }

        /// <summary>Whether vacation time is permitted for Daily games.</summary>
        [Preserve, JsonProperty("allow_vacation")]
        public bool? AllowVacation { get; private set; }

        /// <summary>Number of award places.</summary>
        [Preserve, JsonProperty("winner_places")]
        public int? WinnerPlaces { get; private set; }

        /// <summary>Reported number of players registered.</summary>
        [Preserve, JsonProperty("registered_user_count")]
        public int? RegisteredUserCount { get; private set; }

        /// <summary>Games scheduled between each pair.</summary>
        [Preserve, JsonProperty("games_per_opponent")]
        public int? GamesPerOpponent { get; private set; }

        /// <summary>Total number of rounds reported by the event.</summary>
        [Preserve, JsonProperty("total_rounds")]
        public int? TotalRounds { get; private set; }

        /// <summary>Games against one opponent that can proceed simultaneously.</summary>
        [Preserve, JsonProperty("concurrent_games_per_opponent")]
        public int? ConcurrentGamesPerOpponent { get; private set; }
    }

    /// <summary>Participant fields vary by scope. Status appears on the roster and scores appear in a group.</summary>
    [Preserve]
    public sealed class TournamentPlayer
    {
        /// <summary>Public username of the participant.</summary>
        [Preserve, JsonProperty("username", Required = Required.Always)]
        public string Username { get; private set; }

        /// <summary>Event-level participation status, if supplied.</summary>
        [Preserve, JsonProperty("status")]
        public string Status { get; private set; }

        /// <summary>True or false after advancement has been determined. Null means unknown.</summary>
        [Preserve, JsonProperty("is_advancing")]
        public bool? IsAdvancing { get; private set; }

        /// <summary>Group points including fractional scores and published adjustments.</summary>
        [Preserve, JsonProperty("points")]
        public double? Points { get; private set; }

        /// <summary>Published group tiebreak score.</summary>
        [Preserve, JsonProperty("tie_break")]
        public double? TieBreak { get; private set; }
    }

    /// <summary>Public group resources and participants in one round of play.</summary>
    [Preserve]
    public sealed class TournamentRound
    {
        /// <summary>Links to the round's group resources.</summary>
        [Preserve, JsonProperty("groups", Required = Required.Always)]
        public string[] Groups { get; private set; }

        /// <summary>Round participants with advancement flags where known.</summary>
        [Preserve, JsonProperty("players", Required = Required.Always)]
        public TournamentPlayer[] Players { get; private set; }

        [Preserve, OnDeserialized]
        void Validate(StreamingContext context)
        {
            CollectionItems.Check(Groups, nameof(Groups));
            CollectionItems.Check(Players, nameof(Players));
        }
    }

    /// <summary>One group within a round, including standings and ongoing or completed games.</summary>
    [Preserve]
    public sealed class TournamentGroup
    {
        /// <summary>Group standings with points and tiebreak values.</summary>
        [Preserve, JsonProperty("players", Required = Required.Always)]
        public TournamentPlayer[] Players { get; private set; }

        /// <summary>Game snapshots for the group, including their current or final positions.</summary>
        [Preserve, JsonProperty("games", Required = Required.Always)]
        public GameDetails[] Games { get; private set; }

        /// <summary>Usernames the service lists as removed from the group.</summary>
        [Preserve, JsonProperty("fair_play_removals")]
        public string[] FairPlayRemovals { get; private set; } = Array.Empty<string>();

        [Preserve, OnDeserialized]
        void Validate(StreamingContext context)
        {
            CollectionItems.Check(Players, nameof(Players));
            CollectionItems.Check(Games, nameof(Games));
            CollectionItems.Check(FairPlayRemovals, nameof(FairPlayRemovals));
        }
    }
}
