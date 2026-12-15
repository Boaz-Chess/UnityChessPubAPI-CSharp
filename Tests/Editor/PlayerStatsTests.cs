using System.Threading.Tasks;
using Newtonsoft.Json;
using NUnit.Framework;

namespace ChessPubApi.Tests
{
    /// <summary>
    /// Parse synthetic player data through the public client, including the HTTP
    /// response decoder and cache. No test depends on a particular account's scores.
    /// </summary>
    public sealed class PlayerStatsTests
    {
        static Task<PlayerStats> ReadStats(string json)
        {
            var client = new ChessComClient((url, cached, token) =>
            {
                Assert.That(url, Is.EqualTo("https://api.chess.com/pub/player/example/stats"));
                return Task.FromResult(new Response { Status = 200, Body = json });
            });
            return client.GetStatsAsync("Example");
        }

        [Test]
        public async Task AllCategoriesCoexistAndUseTheirOwnValues()
        {
            // Distinct numbers detect swapped high/low entries, daily/best results
            // and attempts incorrectly read as scores. The high date exceeds Int32.
            var stats = await ReadStats(@"{
                ""chess_blitz"":{""last"":{""rating"":1320}},
                ""fide"":1642,
                ""tactics"":{
                    ""highest"":{""rating"":1781,""date"":2200000000},
                    ""lowest"":{""rating"":910,""date"":1500000000}
                },
                ""puzzle_rush"":{
                    ""daily"":{""total_attempts"":12,""score"":9},
                    ""best"":{""total_attempts"":35,""score"":32}
                }
            }");

            Assert.That(stats.Blitz.Last.Rating, Is.EqualTo(1320));
            Assert.That(stats.Fide, Is.EqualTo(1642));
            Assert.That(stats.Tactics.Highest.Rating, Is.EqualTo(1781));
            Assert.That(stats.Tactics.Highest.Date, Is.EqualTo(2200000000L));
            Assert.That(stats.Tactics.Lowest.Rating, Is.EqualTo(910));
            Assert.That(stats.Tactics.Lowest.Date, Is.EqualTo(1500000000L));
            Assert.That(stats.PuzzleRush.Daily.TotalAttempts, Is.EqualTo(12));
            Assert.That(stats.PuzzleRush.Daily.Score, Is.EqualTo(9));
            Assert.That(stats.PuzzleRush.Best.TotalAttempts, Is.EqualTo(35));
            Assert.That(stats.PuzzleRush.Best.Score, Is.EqualTo(32));
        }

        [TestCase(@"{}")]
        [TestCase(@"{""fide"":null,""tactics"":null,""puzzle_rush"":null}")]
        [TestCase(@"{""chess_daily"":{""last"":{""rating"":880}}}")]
        public async Task UnpublishedCategoriesRemainNull(string json)
        {
            var stats = await ReadStats(json);
            Assert.That(stats.Fide, Is.Null);
            Assert.That(stats.Tactics, Is.Null);
            Assert.That(stats.PuzzleRush, Is.Null);
        }

        [Test]
        public async Task EqualTacticsRecordsAndEmptyRushCanAppearWithoutGames()
        {
            var stats = await ReadStats(@"{
                ""fide"":0,
                ""tactics"":{
                    ""highest"":{""rating"":725,""date"":1700000000},
                    ""lowest"":{""rating"":725,""date"":1700000000}
                },
                ""puzzle_rush"":{}
            }");

            Assert.That(stats.Fide, Is.Zero);
            Assert.That(stats.Tactics.Highest.Rating, Is.EqualTo(725));
            Assert.That(stats.Tactics.Lowest.Rating, Is.EqualTo(725));
            Assert.That(stats.Tactics.Lowest.Date, Is.EqualTo(stats.Tactics.Highest.Date));
            Assert.That(stats.PuzzleRush, Is.Not.Null);
            Assert.That(stats.PuzzleRush.Best, Is.Null);
            Assert.That(stats.PuzzleRush.Daily, Is.Null);
            Assert.That(stats.Rapid, Is.Null);
        }

        [Test]
        public async Task EmptyAndPartiallyPopulatedEntriesPreserveMissingNumbers()
        {
            var stats = await ReadStats(@"{
                ""tactics"":{""highest"":{""date"":0},""lowest"":{}},
                ""puzzle_rush"":{""daily"":{""score"":0},""best"":{""total_attempts"":0}}
            }");

            Assert.That(stats.Tactics.Highest.Date, Is.Zero);
            Assert.That(stats.Tactics.Highest.Rating, Is.Null);
            Assert.That(stats.Tactics.Lowest.Rating, Is.Null);
            Assert.That(stats.Tactics.Lowest.Date, Is.Null);
            Assert.That(stats.PuzzleRush.Daily.Score, Is.Zero);
            Assert.That(stats.PuzzleRush.Daily.TotalAttempts, Is.Null);
            Assert.That(stats.PuzzleRush.Best.Score, Is.Null);
            Assert.That(stats.PuzzleRush.Best.TotalAttempts, Is.Zero);
        }

        [Test]
        public async Task SingleResultsDoNotPopulateTheirMissingCounterparts()
        {
            var stats = await ReadStats(@"{
                ""tactics"":{""highest"":{""rating"":1281,""new_field"":true}},
                ""puzzle_rush"":{""best"":{""score"":19,""total_attempts"":21},""daily"":null}
            }");
            Assert.That(stats.Tactics.Highest.Rating, Is.EqualTo(1281));
            Assert.That(stats.Tactics.Highest.Date, Is.Null);
            Assert.That(stats.Tactics.Lowest, Is.Null);
            Assert.That(stats.PuzzleRush.Best.Score, Is.EqualTo(19));
            Assert.That(stats.PuzzleRush.Daily, Is.Null);
        }

        [Test]
        public async Task ProfileAndStatisticsHaveIndependentFideValues()
        {
            // A profile lookup must use its own payload even if a stats response for
            // the same user is still fresh. No implicit fallback or second lookup.
            int calls = 0;
            var client = new ChessComClient((url, cached, token) =>
            {
                calls++;
                return Task.FromResult(new Response
                {
                    Status = 200, CacheControl = "max-age=60",
                    Body = url.EndsWith("/stats", System.StringComparison.Ordinal)
                        ? @"{""fide"":1415}" : @"{""username"":""Example"",""fide"":1420}"
                });
            });

            var first = await client.GetStatsAsync("example");
            var profile = await client.GetProfileAsync("example");
            var repeated = await client.GetStatsAsync("example");
            Assert.That(profile.Fide, Is.EqualTo(1420));
            Assert.That(first.Fide, Is.EqualTo(1415));
            Assert.That(repeated.Fide, Is.EqualTo(first.Fide));
            Assert.That(calls, Is.EqualTo(2));
        }

        [TestCase(@"{""fide"":""unknown""}")]
        [TestCase(@"{""tactics"":[]}")]
        [TestCase(@"{""tactics"":{""highest"":{""date"":""yesterday""}}}")]
        [TestCase(@"{""puzzle_rush"":{""best"":[]}}")]
        [TestCase(@"{""puzzle_rush"":{""daily"":{""total_attempts"":""many""}}}")]
        [TestCase(@"{""puzzle_rush"":{""best"":{""score"":""invalid""}}}")]
        public async Task MalformedDataCannotPoisonTheStatsCache(string malformed)
        {
            int calls = 0;
            var client = new ChessComClient((url, cached, token) =>
            {
                Assert.That(cached, Is.Null);
                return Task.FromResult(new Response
                {
                    Status = 200, CacheControl = "max-age=60", ETag = "v1",
                    Body = ++calls == 1 ? malformed : @"{""fide"":1280}"
                });
            });
            try
            {
                await client.GetStatsAsync("example");
                Assert.Fail("Malformed stats were accepted.");
            }
            catch (PubApiException error)
            {
                Assert.That(error.StatusCode, Is.EqualTo(200));
                Assert.That(error.InnerException, Is.InstanceOf<JsonException>());
            }
            Assert.That((await client.GetStatsAsync("example")).Fide, Is.EqualTo(1280));
            Assert.That(calls, Is.EqualTo(2));
        }
    }
}
