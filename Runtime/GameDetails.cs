using System;
using System.Runtime.Serialization;
using Newtonsoft.Json;
using UnityEngine.Scripting;

namespace ChessPubApi
{
    /// <summary>A Daily, tournament or team game. The position and notation can change until the game ends.</summary>
    [Preserve]
    public sealed class GameDetails
    {
        /// <summary>Public game page. Identifies this game across successive lookups.</summary>
        [Preserve, JsonProperty("url", Required = Required.Always)]
        public string Url { get; private set; }

        /// <summary>White player. An ongoing game may provide only the profile URL.</summary>
        [Preserve, JsonProperty("white", Required = Required.Always)]
        [JsonConverter(typeof(GamePlayerConverter))]
        public GamePlayer White { get; private set; }

        /// <summary>Black player, with rating and result when the server includes them.</summary>
        [Preserve, JsonProperty("black", Required = Required.Always)]
        [JsonConverter(typeof(GamePlayerConverter))]
        public GamePlayer Black { get; private set; }

        /// <summary>Color whose turn it is, when the game is in progress.</summary>
        [Preserve, JsonProperty("turn")]
        public string Turn { get; private set; }

        /// <summary>Deadline in Unix seconds. Zero can indicate vacation. Missing on finished games.</summary>
        [Preserve, JsonProperty("move_by")]
        public long? MoveBy { get; private set; }

        /// <summary>Color that offered a draw, if a draw offer is pending.</summary>
        [Preserve, JsonProperty("draw_offer")]
        public string DrawOffer { get; private set; }

        /// <summary>Most recent game activity in Unix seconds.</summary>
        [Preserve, JsonProperty("last_activity")]
        public long? LastActivity { get; private set; }

        /// <summary>Start of play in Unix seconds, when supplied.</summary>
        [Preserve, JsonProperty("start_time")]
        public long? StartTime { get; private set; }

        /// <summary>Completion time in Unix seconds. An active game has no completion time.</summary>
        [Preserve, JsonProperty("end_time")]
        public long? EndTime { get; private set; }

        /// <summary>Whether the game affects ratings, if reported.</summary>
        [Preserve, JsonProperty("rated")]
        public bool? Rated { get; private set; }

        /// <summary>PGN time control string. Daily games can use a per-move time allowance.</summary>
        [Preserve, JsonProperty("time_control")]
        public string TimeControl { get; private set; }

        /// <summary>Published time category, such as daily or rapid.</summary>
        [Preserve, JsonProperty("time_class")]
        public string TimeClass { get; private set; }

        /// <summary>Chess variant. Check this before interpreting the position or move record.</summary>
        [Preserve, JsonProperty("rules")]
        public string Rules { get; private set; }

        /// <summary>Current or final position in Forsyth–Edwards Notation.</summary>
        [Preserve, JsonProperty("fen")]
        public string Fen { get; private set; }

        /// <summary>Published Portable Game Notation, which may be incomplete while play continues.</summary>
        [Preserve, JsonProperty("pgn")]
        public string Pgn { get; private set; }

        /// <summary>Opening reference when identified by the server.</summary>
        [Preserve, JsonProperty("eco")]
        public string Eco { get; private set; }

        /// <summary>Link to the parent tournament when applicable.</summary>
        [Preserve, JsonProperty("tournament")]
        public string TournamentUrl { get; private set; }

        /// <summary>Link to the parent team match when applicable.</summary>
        [Preserve, JsonProperty("match")]
        public string MatchUrl { get; private set; }

        /// <summary>Optional accuracy scores if previously calculated and published.</summary>
        [Preserve, JsonProperty("accuracies")]
        public GameAccuracies Accuracies { get; private set; }
    }

    /// <summary>Published accuracy percentages. An absent score is distinct from zero.</summary>
    [Preserve]
    public sealed class GameAccuracies
    {
        /// <summary>White's accuracy percentage, when available.</summary>
        [Preserve, JsonProperty("white")]
        public double? White { get; private set; }

        /// <summary>Black's accuracy percentage, when available.</summary>
        [Preserve, JsonProperty("black")]
        public double? Black { get; private set; }
    }

    /// <summary>A compact entry in a player's Daily action list. It can represent a move or a draw decision.</summary>
    [Preserve]
    public sealed class DailyGameAction
    {
        /// <summary>Public URL of the game awaiting attention.</summary>
        [Preserve, JsonProperty("url", Required = Required.Always)]
        public string Url { get; private set; }

        /// <summary>Deadline in Unix seconds. Zero can indicate a draw offer outside the player's turn.</summary>
        [Preserve, JsonProperty("move_by", Required = Required.Always)]
        public long MoveBy { get; private set; }

        /// <summary>True when the player has received a draw offer. The field may be omitted.</summary>
        [Preserve, JsonProperty("draw_offer")]
        public bool? DrawOffer { get; private set; }

        /// <summary>Time of the most recent recorded action, in Unix seconds.</summary>
        [Preserve, JsonProperty("last_activity")]
        public long? LastActivity { get; private set; }
    }

    // The two player game endpoints share a JSON key but have different element types.
    [Preserve]
    internal sealed class DailyGames
    {
        [Preserve, JsonProperty("games", Required = Required.Always)]
        public GameDetails[] Games { get; private set; }

        [Preserve, OnDeserialized]
        void Validate(StreamingContext context)
        {
            CollectionItems.Check(Games, nameof(Games));
        }
    }

    // The compact action list uses a boolean draw offer rather than the offering color.
    [Preserve]
    internal sealed class DailyActions
    {
        [Preserve, JsonProperty("games", Required = Required.Always)]
        public DailyGameAction[] Games { get; private set; }

        [Preserve, OnDeserialized]
        void Validate(StreamingContext context)
        {
            CollectionItems.Check(Games, nameof(Games));
        }
    }

    // Active games use a profile URL for each color. Finished games generally
    // supply a rating and result object instead. The converter is attached to the
    // two GameDetails properties only, so object decoding cannot recurse into it.
    [Preserve]
    internal sealed class GamePlayerConverter : JsonConverter
    {
        public override bool CanConvert(Type objectType) => objectType == typeof(GamePlayer);
        public override bool CanWrite => false;

        public override object ReadJson(JsonReader reader, Type type, object existing, JsonSerializer serializer)
        {
            switch (reader.TokenType)
            {
                case JsonToken.String:
                    return GamePlayer.FromProfile((string)reader.Value);
                case JsonToken.StartObject:
                    var player = serializer.Deserialize<GamePlayer>(reader);
                    if (string.IsNullOrWhiteSpace(player?.Username) && string.IsNullOrWhiteSpace(player?.ProfileUrl))
                        throw new JsonSerializationException("Game participant has no username or profile URL.");
                    return player;
                default:
                    throw new JsonSerializationException("Expected a player object or profile URL.");
            }
        }

        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer) =>
            throw new NotSupportedException();
    }

    // JSON arrays can legitimately be empty. A null entry, on the other hand,
    // would break normal iteration in a game script. Reject malformed collections
    // during decoding so the cache never retains an unusable response.
    internal static class CollectionItems
    {
        internal static void Check<T>(T[] items, string name) where T : class
        {
            if (items == null || Array.IndexOf(items, null) >= 0)
                throw new JsonSerializationException("Invalid collection in " + name + ".");
        }
    }
}
