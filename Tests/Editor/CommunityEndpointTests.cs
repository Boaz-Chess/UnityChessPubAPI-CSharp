using System;
using System.Threading.Tasks;
using NUnit.Framework;

namespace ChessPubApi.Tests
{
    /// <summary>
    /// Successful responses for all fifteen additional public Postman requests.
    /// The paths match the collection examples. The JSON is synthetic so tests stay
    /// reproducible as membership, standings and active games change on Chess.com.
    /// </summary>
    public sealed class CommunityEndpointTests
    {
        const string Club = "pro-chess-league-late-qualifier";
        const string Event = "-33rd-chesscom-quick-knockouts-1401-1600";

        // Keep the transport fake at the HTTP boundary. This still exercises the
        // real public method, route construction, decoder, cache and request gate.
        static ChessComClient Reply(string path, string json) =>
            new ChessComClient((url, cached, token) =>
            {
                Assert.That(url, Is.EqualTo("https://api.chess.com/pub/" + path));
                return Task.FromResult(new Response { Status = 200, Body = json });
            });

        [Test]
        public async Task ActiveDailyGameUsesProfileLinksAndPreservesVacationDeadline()
        {
            var api = Reply("player/erik/games", @"{""games"":[{
                ""url"":""https://www.chess.com/game/daily/1"",
                ""white"":""https://api.chess.com/pub/player/ExampleOne"",
                ""black"":""https://api.chess.com/pub/player/example-two"",
                ""turn"":""black"",""move_by"":0,""draw_offer"":""white"",""last_activity"":2200000000,
                ""start_time"":2100000000,""time_control"":""1/86400"",""time_class"":""daily"",
                ""rules"":""chess960"",""fen"":""position"",""pgn"":""1. d4 *"",""rated"":false
            }]}");
            var game = (await api.GetDailyGamesAsync(" Erik "))[0];
            Assert.That(game.White.Username, Is.EqualTo("ExampleOne"));
            Assert.That(game.Black.ProfileUrl, Does.EndWith("/example-two"));
            Assert.That(game.Black.Rating, Is.Null);
            Assert.That(game.Turn, Is.EqualTo("black"));
            Assert.That(game.DrawOffer, Is.EqualTo("white"));
            Assert.That(game.MoveBy, Is.Zero);
            Assert.That(game.LastActivity, Is.EqualTo(2200000000L));
            Assert.That(game.EndTime, Is.Null);
            Assert.That(game.Rated, Is.False);
            Assert.That(game.Rules, Is.EqualTo("chess960"));
            Assert.That(game.Pgn, Is.EqualTo("1. d4 *"));
        }

        [Test]
        public async Task ActionListKeepsDrawOffersSeparateFromMoveDeadlines()
        {
            var api = Reply("player/erik/games/to-move", @"{""games"":[
                {""url"":""offer"",""move_by"":0,""draw_offer"":true},
                {""url"":""move"",""move_by"":2200000001,""last_activity"":2200000000}
            ]}");
            var actions = await api.GetGamesToMoveAsync("ERIK");
            Assert.That(actions.Length, Is.EqualTo(2));
            Assert.That(actions[0].DrawOffer, Is.True);
            Assert.That(actions[0].MoveBy, Is.Zero);
            Assert.That(actions[1].DrawOffer, Is.Null);
            Assert.That(actions[1].MoveBy, Is.EqualTo(2200000001L));
        }

        [Test]
        public async Task PlayerClubEntriesKeepBothLinksAndMembershipDates()
        {
            var api = Reply("player/erik/clubs", @"{""clubs"":[{
                ""@id"":""api-link"",""url"":""web-link"",""name"":""Example Club"",
                ""joined"":1510000000,""last_activity"":2200000000,""icon"":""icon-link""
            }]}");
            var membership = (await api.GetPlayerClubsAsync("erik"))[0];
            Assert.That(membership.IdUrl, Is.EqualTo("api-link"));
            Assert.That(membership.Url, Is.EqualTo("web-link"));
            Assert.That(membership.Name, Is.EqualTo("Example Club"));
            Assert.That(membership.Joined, Is.EqualTo(1510000000L));
            Assert.That(membership.LastActivity, Is.EqualTo(2200000000L));
        }

        [Test]
        public async Task PlayerTournamentsDistinguishUnplayedEventsFromZeroWins()
        {
            var api = Reply("player/erik/tournaments", @"{
                ""finished"":[{""url"":""first"",""@id"":""id"",""wins"":0,""draws"":1,""losses"":2,
                    ""points_awarded"":0.5,""placement"":3,""total_players"":4,""status"":""eliminated""}],
                ""in_progress"":[{""url"":""second"",""status"":""active""}],
                ""registered"":[{""url"":""third"",""status"":""invited""}]
            }");
            var events = await api.GetPlayerTournamentsAsync("erik");
            Assert.That(events.Finished[0].Wins, Is.Zero);
            Assert.That(events.Finished[0].PointsAwarded, Is.EqualTo(0.5));
            Assert.That(events.Finished[0].TotalPlayers, Is.EqualTo(4));
            Assert.That(events.InProgress[0].Placement, Is.Null);
            Assert.That(events.Registered[0].Wins, Is.Null);
            Assert.That(events.Registered[0].Status, Is.EqualTo("invited"));
        }

        [Test]
        public async Task TitledPlayerLookupNormalizesOnlyTheTitle()
        {
            var api = Reply("titled/GM", @"{""players"":[""ExampleOne"",""example-two""]}");
            Assert.That(await api.GetTitledPlayersAsync(" gm "), Is.EqualTo(new[] { "ExampleOne", "example-two" }));
        }

        [Test]
        public async Task ClubLookupUsesTheSlugAndReadsANumericId()
        {
            var api = Reply("club/" + Club, @"{
                ""@id"":""profile"",""club_id"":5000000000,""name"":""Example"",
                ""average_daily_rating"":1487.5,""members_count"":3,""visibility"":""public"",
                ""admin"":[""admin-link""],""description"":""Meet on Fridays.""
            }");
            var club = await api.GetClubAsync(" " + Club + " ");
            Assert.That(club.ClubId, Is.EqualTo(5000000000L));
            Assert.That(club.AverageDailyRating, Is.EqualTo(1487.5));
            Assert.That(club.MembersCount, Is.EqualTo(3));
            Assert.That(club.Admins[0], Is.EqualTo("admin-link"));
            Assert.That(club.Icon, Is.Null);
        }

        [Test]
        public async Task ClubActivityBucketsRetainTheirOwnMembers()
        {
            var api = Reply("club/" + Club + "/members", @"{
                ""weekly"":[{""username"":""A"",""joined"":""2200000000""}],
                ""monthly"":[], ""all_time"":[{""username"":""B"",""joined"":1500000000}]
            }");
            var members = await api.GetClubMembersAsync(Club);
            Assert.That(members.Weekly[0].Joined, Is.EqualTo(2200000000L));
            Assert.That(members.Monthly, Is.Empty);
            Assert.That(members.AllTime[0].Username, Is.EqualTo("B"));
        }

        [Test]
        public async Task TournamentPreservesLeadingHyphenAndEventSettings()
        {
            var api = Reply("tournament/" + Event, @"{
                ""name"":""Example event"",""creator"":""Host"",""status"":""finished"",
                ""finish_time"":2200000000,""settings"":{
                    ""type"":""round_robin"",""is_rated"":true,""is_invite_only"":false,
                    ""time_control"":""1/259200"",""total_rounds"":2,""use_tiebreak"":true,
                    ""concurrent_games_per_opponent"":1,""user_advance_count"":2
                },""players"":[{""username"":""A"",""status"":""winner""}],""rounds"":[""r1"",""r2""]
            }");
            var result = await api.GetTournamentAsync(Event);
            Assert.That(result.Settings.IsRated, Is.True);
            Assert.That(result.Settings.IsInviteOnly, Is.False);
            Assert.That(result.Settings.IsOfficial, Is.Null);
            Assert.That(result.Settings.TotalRounds, Is.EqualTo(2));
            Assert.That(result.Settings.UserAdvanceCount, Is.EqualTo(2));
            Assert.That(result.Players[0].Status, Is.EqualTo("winner"));
            Assert.That(result.Rounds.Length, Is.EqualTo(2));
            Assert.That(result.FinishTime, Is.EqualTo(2200000000L));
        }

        [Test]
        public async Task RoundSeparatesUndecidedFromEliminated()
        {
            var api = Reply("tournament/" + Event + "/1", @"{
                ""groups"":[""group-1""],
                ""players"":[{""username"":""A"",""is_advancing"":false},{""username"":""B""}]
            }");
            var round = await api.GetTournamentRoundAsync(Event, 1);
            Assert.That(round.Groups[0], Is.EqualTo("group-1"));
            Assert.That(round.Players[0].IsAdvancing, Is.False);
            Assert.That(round.Players[1].IsAdvancing, Is.Null);
        }

        [Test]
        public async Task TournamentGroupAcceptsMixedStagesAndFractionalStandings()
        {
            // A group can contain URL-only participants and fully scored games
            // in the same payload. No additional profile request should be needed.
            var api = Reply("tournament/" + Event + "/1/1", @"{
                ""players"":[{""username"":""A"",""points"":1.5,""tie_break"":3.25,""is_advancing"":true}],
                ""fair_play_removals"":[""C""],
                ""games"":[
                    {""url"":""active"",""white"":""https://api.chess.com/pub/player/a"",
                        ""black"":""https://api.chess.com/pub/player/b"",""turn"":""white""},
                    {""url"":""finished"",""white"":{""username"":""B"",""rating"":1234,""result"":""resigned""},
                        ""black"":{""username"":""A"",""@id"":""profile"",""uuid"":""id"",""result"":""win""},
                        ""tournament"":""event"",""end_time"":2200000000,""pgn"":""1. e4 0-1""}
                ]
            }");
            var group = await api.GetTournamentGroupAsync(Event, 1, 1);
            Assert.That(group.Players[0].Points, Is.EqualTo(1.5));
            Assert.That(group.Players[0].TieBreak, Is.EqualTo(3.25));
            Assert.That(group.FairPlayRemovals, Is.EquivalentTo(new[] { "C" }));
            Assert.That(group.Games[0].White.Username, Is.EqualTo("a"));
            Assert.That(group.Games[1].White.Rating, Is.EqualTo(1234));
            Assert.That(group.Games[1].Black.Result, Is.EqualTo("win"));
            Assert.That(group.Games[1].Black.ProfileUrl, Is.EqualTo("profile"));
            Assert.That(group.Games[1].Black.Uuid, Is.EqualTo("id"));
            Assert.That(group.Games[1].TournamentUrl, Is.EqualTo("event"));
        }

        [Test]
        public async Task TeamMatchPreservesBothRostersAndPerColorResults()
        {
            var api = Reply("match/53", @"{
                ""name"":""Club match"",""boards"":1,""status"":""finished"",
                ""settings"":{""rules"":""chess"",""autostart"":true,""min_required_games"":10},
                ""teams"":{
                    ""team1"":{""name"":""East"",""score"":1.5,""players"":[{
                        ""username"":""A"",""board"":""board"",""stats"":""stats"",
                        ""played_as_white"":""win"",""played_as_black"":""agreed""}]},
                    ""team2"":{""name"":""West"",""score"":0.5,""players"":[{
                        ""username"":""B"",""rating"":1500,""rd"":42.5,""timeout_percent"":1.25}]}
                }
            }");
            var match = await api.GetTeamMatchAsync(53);
            Assert.That(match.Settings.AutoStart, Is.True);
            Assert.That(match.Settings.MinRequiredGames, Is.EqualTo(10));
            Assert.That(match.Teams.Team1.Score, Is.EqualTo(1.5));
            Assert.That(match.Teams.Team1.Players[0].PlayedAsBlack, Is.EqualTo("agreed"));
            Assert.That(match.Teams.Team1.FairPlayRemovals, Is.Empty);
            Assert.That(match.Teams.Team2.Players[0].RatingDeviation, Is.EqualTo(42.5));
            Assert.That(match.Teams.Team2.Players[0].TimeoutPercent, Is.EqualTo(1.25));
        }

        [Test]
        public async Task MatchBoardIndexesScoresByUsernameRatherThanColor()
        {
            var api = Reply("match/53/1", @"{
                ""board_scores"":{""Player-A"":0.5,""player_b"":1.5},
                ""games"":[{""url"":""game"",""match"":""match-url"",""accuracies"":{""white"":91.25},
                    ""white"":{""username"":""player_b"",""team"":""west""},
                    ""black"":{""username"":""Player-A"",""team"":""east""}}]
            }");
            var board = await api.GetTeamMatchBoardAsync(53, 1);
            Assert.That(board.BoardScores["Player-A"], Is.EqualTo(0.5));
            Assert.That(board.BoardScores["player_b"], Is.EqualTo(1.5));
            Assert.That(board.Games[0].Black.TeamUrl, Is.EqualTo("east"));
            Assert.That(board.Games[0].Accuracies.White, Is.EqualTo(91.25));
            Assert.That(board.Games[0].Accuracies.Black, Is.Null);
            Assert.That(board.Games[0].MatchUrl, Is.EqualTo("match-url"));
        }

        [Test]
        public async Task CountryProfileNormalizesCountryCode()
        {
            var api = Reply("country/DE", @"{""@id"":""country-url"",""code"":""DE"",""name"":""Germany""}");
            var country = await api.GetCountryAsync(" de ");
            Assert.That(country.Code, Is.EqualTo("DE"));
            Assert.That(country.Name, Is.EqualTo("Germany"));
            Assert.That(country.IdUrl, Is.EqualTo("country-url"));
        }

        [Test]
        public async Task CountryPlayersRetainsServiceCoverageNote()
        {
            var api = Reply("country/DE/players", @"{""players"":[""A""],""comment"":""Partial list""}");
            var list = await api.GetCountryPlayersAsync("DE");
            Assert.That(list.Players[0], Is.EqualTo("A"));
            Assert.That(list.Comment, Is.EqualTo("Partial list"));
        }

        [Test]
        public async Task CountryClubsReturnsUrlsWithoutFetchingThem()
        {
            var api = Reply("country/DE/clubs", @"{""clubs"":[""https://api.chess.com/pub/club/example""]}");
            var urls = await api.GetCountryClubsAsync("de");
            Assert.That(urls, Is.EqualTo(new[] { "https://api.chess.com/pub/club/example" }));
        }
    }
}
