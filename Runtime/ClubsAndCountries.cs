using System;
using System.Runtime.Serialization;
using Newtonsoft.Json;
using UnityEngine.Scripting;

namespace ChessPubApi
{
    /// <summary>A club listed on a player's profile, including activity specific to that membership.</summary>
    [Preserve]
    public sealed class ClubMembership
    {
        /// <summary>Published resource identifier for the club.</summary>
        [Preserve, JsonProperty("@id")]
        public string IdUrl { get; private set; }

        /// <summary>Club display name, which may differ from its URL identifier.</summary>
        [Preserve, JsonProperty("name", Required = Required.Always)]
        public string Name { get; private set; }

        /// <summary>Club link as supplied by the player endpoint.</summary>
        [Preserve, JsonProperty("url")]
        public string Url { get; private set; }

        /// <summary>Optional icon URL. No image is downloaded.</summary>
        [Preserve, JsonProperty("icon")]
        public string Icon { get; private set; }

        /// <summary>Time the player joined the club, in Unix seconds.</summary>
        [Preserve, JsonProperty("joined")]
        public long? Joined { get; private set; }

        /// <summary>Most recent activity reported for the membership, in Unix seconds.</summary>
        [Preserve, JsonProperty("last_activity")]
        public long? LastActivity { get; private set; }
    }

    /// <summary>A public club profile. Its permanent numeric ID and the URL slug have different purposes.</summary>
    [Preserve]
    public sealed class ClubProfile
    {
        /// <summary>Public API resource URL for this club.</summary>
        [Preserve, JsonProperty("@id")]
        public string IdUrl { get; private set; }

        /// <summary>Published display name.</summary>
        [Preserve, JsonProperty("name", Required = Required.Always)]
        public string Name { get; private set; }

        /// <summary>Numeric identifier intended to remain stable across name changes.</summary>
        [Preserve, JsonProperty("club_id")]
        public long? ClubId { get; private set; }

        /// <summary>Club page on the website.</summary>
        [Preserve, JsonProperty("url")]
        public string Url { get; private set; }

        /// <summary>Optional club icon URL.</summary>
        [Preserve, JsonProperty("icon")]
        public string Icon { get; private set; }

        /// <summary>API URL of the country associated with the club.</summary>
        [Preserve, JsonProperty("country")]
        public string Country { get; private set; }

        /// <summary>Average Daily chess rating when available.</summary>
        [Preserve, JsonProperty("average_daily_rating")]
        public double? AverageDailyRating { get; private set; }

        /// <summary>Total member count reported for this snapshot.</summary>
        [Preserve, JsonProperty("members_count")]
        public int? MembersCount { get; private set; }

        /// <summary>Club creation time in Unix seconds.</summary>
        [Preserve, JsonProperty("created")]
        public long? Created { get; private set; }

        /// <summary>Last reported club activity in Unix seconds.</summary>
        [Preserve, JsonProperty("last_activity")]
        public long? LastActivity { get; private set; }

        /// <summary>Published visibility setting, such as public or private.</summary>
        [Preserve, JsonProperty("visibility")]
        public string Visibility { get; private set; }

        /// <summary>Website link to request membership. The client never submits requests.</summary>
        [Preserve, JsonProperty("join_request")]
        public string JoinRequestUrl { get; private set; }

        /// <summary>Public administrator references supplied by the club.</summary>
        [Preserve, JsonProperty("admin")]
        public string[] Admins { get; private set; } = Array.Empty<string>();

        /// <summary>Club description as supplied. Treat it as untrusted text when displaying it.</summary>
        [Preserve, JsonProperty("description")]
        public string Description { get; private set; }

        [Preserve, OnDeserialized]
        void Validate(StreamingContext context)
        {
            CollectionItems.Check(Admins, nameof(Admins));
        }
    }

    /// <summary>Members grouped by club activity. These groups may lag behind individual visits or posts.</summary>
    [Preserve]
    public sealed class ClubMembers
    {
        /// <summary>Members in the weekly activity group.</summary>
        [Preserve, JsonProperty("weekly", Required = Required.Always)]
        public ClubMember[] Weekly { get; private set; }

        /// <summary>Members in the monthly activity group.</summary>
        [Preserve, JsonProperty("monthly", Required = Required.Always)]
        public ClubMember[] Monthly { get; private set; }

        /// <summary>Members in the remaining all-time group. This is not the union of all three lists.</summary>
        [Preserve, JsonProperty("all_time", Required = Required.Always)]
        public ClubMember[] AllTime { get; private set; }

        [Preserve, OnDeserialized]
        void Validate(StreamingContext context)
        {
            CollectionItems.Check(Weekly, nameof(Weekly));
            CollectionItems.Check(Monthly, nameof(Monthly));
            CollectionItems.Check(AllTime, nameof(AllTime));
        }
    }

    /// <summary>Public membership record in one club activity group.</summary>
    [Preserve]
    public sealed class ClubMember
    {
        /// <summary>Public username in its display casing.</summary>
        [Preserve, JsonProperty("username", Required = Required.Always)]
        public string Username { get; private set; }

        /// <summary>Date the player joined this club, in Unix seconds.</summary>
        [Preserve, JsonProperty("joined")]
        public long? Joined { get; private set; }
    }

    /// <summary>Country information for the two-letter code used by Chess.com.</summary>
    [Preserve]
    public sealed class CountryProfile
    {
        /// <summary>API URL of the country profile.</summary>
        [Preserve, JsonProperty("@id")]
        public string IdUrl { get; private set; }

        /// <summary>Country code returned by the server.</summary>
        [Preserve, JsonProperty("code", Required = Required.Always)]
        public string Code { get; private set; }

        /// <summary>Published country name.</summary>
        [Preserve, JsonProperty("name", Required = Required.Always)]
        public string Name { get; private set; }
    }

    /// <summary>Recent player activity for a country. The service can limit the returned list.</summary>
    [Preserve]
    public sealed class CountryPlayers
    {
        /// <summary>Public usernames. This is a snapshot and may be incomplete.</summary>
        [Preserve, JsonProperty("players", Required = Required.Always)]
        public string[] Players { get; private set; }

        /// <summary>Server note describing coverage or limits, when supplied.</summary>
        [Preserve, JsonProperty("comment")]
        public string Comment { get; private set; }

        [Preserve, OnDeserialized]
        void Validate(StreamingContext context)
        {
            CollectionItems.Check(Players, nameof(Players));
        }
    }

    // Contains membership records, unlike the country endpoint's club URL strings.
    [Preserve]
    internal sealed class Memberships
    {
        [Preserve, JsonProperty("clubs", Required = Required.Always)]
        public ClubMembership[] Clubs { get; private set; }

        [Preserve, OnDeserialized]
        void Validate(StreamingContext context)
        {
            CollectionItems.Check(Clubs, nameof(Clubs));
        }
    }

    // Keep the club URLs unchanged and never issue follow-up lookups automatically.
    [Preserve]
    internal sealed class CountryClubs
    {
        [Preserve, JsonProperty("clubs", Required = Required.Always)]
        public string[] Clubs { get; private set; }

        [Preserve, OnDeserialized]
        void Validate(StreamingContext context)
        {
            CollectionItems.Check(Clubs, nameof(Clubs));
        }
    }

    // Title results are usernames with their original display casing.
    [Preserve]
    internal sealed class TitledPlayers
    {
        [Preserve, JsonProperty("players", Required = Required.Always)]
        public string[] Players { get; private set; }

        [Preserve, OnDeserialized]
        void Validate(StreamingContext context)
        {
            CollectionItems.Check(Players, nameof(Players));
        }
    }
}
