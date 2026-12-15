using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace ChessPubApi.Tests
{
    /// <summary>
    /// Validate identifiers before sending anything. The throwing transport makes
    /// accidental requests fail even when a test expects an input exception.
    /// </summary>
    public sealed class CommunityValidationTests
    {
        static ChessComClient Offline() => new ChessComClient((url, cached, token) =>
            throw new AssertionException("Unexpected request to " + url));

        [TestCase(null)]
        [TestCase("   ")]
        [TestCase("..")]
        [TestCase("https://example.com")]
        [TestCase("club/members")]
        [TestCase(@"club\members")]
        [TestCase("one%2Ftwo")]
        [TestCase("event?format=json")]
        [TestCase("event#part")]
        public void RejectsInvalidSlugsOnEveryRoute(string value)
        {
            var api = Offline();
            Assert.Throws<ArgumentException>(() => { _ = api.GetClubAsync(value); });
            Assert.Throws<ArgumentException>(() => { _ = api.GetClubMembersAsync(value); });
            Assert.Throws<ArgumentException>(() => { _ = api.GetTournamentAsync(value); });
            Assert.Throws<ArgumentException>(() => { _ = api.GetTournamentRoundAsync(value, 1); });
            Assert.Throws<ArgumentException>(() => { _ = api.GetTournamentGroupAsync(value, 1, 1); });
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void OnlyPositiveNumbersAreValid(int number)
        {
            var api = Offline();
            Assert.Throws<ArgumentOutOfRangeException>(() => { _ = api.GetTeamMatchAsync(number); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { _ = api.GetTeamMatchBoardAsync(number, 1); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { _ = api.GetTeamMatchBoardAsync(53, number); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { _ = api.GetTournamentRoundAsync("event", number); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { _ = api.GetTournamentGroupAsync("event", number, 1); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { _ = api.GetTournamentGroupAsync("event", 1, number); });
        }

        [TestCase(null)]
        [TestCase("A")]
        [TestCase("USA")]
        [TestCase("D1")]
        [TestCase("DÉ")]
        [TestCase("IN/clubs")]
        public void CountryCodesRequireTwoAsciiLetters(string value)
        {
            var api = Offline();
            Assert.Throws<ArgumentException>(() => { _ = api.GetCountryAsync(value); });
            Assert.Throws<ArgumentException>(() => { _ = api.GetCountryPlayersAsync(value); });
            Assert.Throws<ArgumentException>(() => { _ = api.GetCountryClubsAsync(value); });
        }

        [TestCase(null)]
        [TestCase("Dr")]
        [TestCase("IM/GM")]
        [TestCase("Grandmaster")]
        public void RejectsInvalidTitles(string value)
        {
            Assert.Throws<ArgumentException>(() => { _ = Offline().GetTitledPlayersAsync(value); });
        }

        [Test]
        public async Task AcceptsAllDocumentedChessTitles()
        {
            foreach (var title in new[] { "GM", "WGM", "IM", "WIM", "FM", "WFM", "NM", "WNM", "CM", "WCM" })
            {
                var api = new ChessComClient((url, cached, token) =>
                {
                    Assert.That(url, Is.EqualTo("https://api.chess.com/pub/titled/" + title));
                    return Task.FromResult(new Response { Status = 200, Body = @"{""players"":[]}" });
                });
                Assert.That(await api.GetTitledPlayersAsync(title.ToLowerInvariant()), Is.Empty);
            }
        }

        [Test]
        public async Task UnicodeSlugsAreEncodedOnceAndIdsAreNotTruncated()
        {
            var api = new ChessComClient((url, cached, token) =>
            {
                if (url.EndsWith("/club/caf%C3%A9-1", StringComparison.Ordinal))
                    return Task.FromResult(new Response { Status = 200, Body = @"{""name"":""Example""}" });
                Assert.That(url, Is.EqualTo("https://api.chess.com/pub/match/4000000000/25"));
                return Task.FromResult(new Response { Status = 200, Body = @"{""games"":[]}" });
            });
            Assert.That((await api.GetClubAsync("café-1")).Name, Is.EqualTo("Example"));
            Assert.That((await api.GetTeamMatchBoardAsync(4000000000L, 25)).Games, Is.Empty);
        }

        [Test]
        public void NewPlayerMethodsShareTheOriginalUsernameGuard()
        {
            var api = Offline();
            const string invalid = "../example";
            Assert.Throws<ArgumentException>(() => { _ = api.GetDailyGamesAsync(invalid); });
            Assert.Throws<ArgumentException>(() => { _ = api.GetGamesToMoveAsync(invalid); });
            Assert.Throws<ArgumentException>(() => { _ = api.GetPlayerClubsAsync(invalid); });
            Assert.Throws<ArgumentException>(() => { _ = api.GetPlayerTournamentsAsync(invalid); });
        }

        // Exercise each new method through its public signature. With an empty
        // object every endpoint must reject the missing required shape. With a
        // pre-cancelled token, none may invoke the transport at all.
        static Task[] Requests(ChessComClient api, CancellationToken token) => new Task[]
        {
            api.GetDailyGamesAsync("test", token),
            api.GetGamesToMoveAsync("test", token),
            api.GetPlayerClubsAsync("test", token),
            api.GetPlayerTournamentsAsync("test", token),
            api.GetTitledPlayersAsync("GM", token),
            api.GetClubAsync("club", token),
            api.GetClubMembersAsync("club", token),
            api.GetTournamentAsync("event", token),
            api.GetTournamentRoundAsync("event", 1, token),
            api.GetTournamentGroupAsync("event", 1, 1, token),
            api.GetTeamMatchAsync(53, token),
            api.GetTeamMatchBoardAsync(53, 1, token),
            api.GetCountryAsync("DE", token),
            api.GetCountryPlayersAsync("DE", token),
            api.GetCountryClubsAsync("DE", token)
        };

        [Test]
        public async Task EveryRouteSupportsCancellation()
        {
            foreach (var task in Requests(Offline(), new CancellationToken(true)))
            {
                try { await task; Assert.Fail("A cancelled lookup returned a result."); }
                catch (OperationCanceledException) { }
            }
        }

        [Test]
        public async Task EveryRouteRejectsMissingRequiredData()
        {
            var api = new ChessComClient((url, cached, token) =>
                Task.FromResult(new Response { Status = 200, Body = "{}" }));
            foreach (var task in Requests(api, CancellationToken.None))
                await ExpectMalformed(task);
        }

        [TestCase(@"{""games"":[null]}")]
        [TestCase(@"{""games"":[{""url"":""game"",""white"":{},""black"":{""username"":""A""}}]}")]
        [TestCase(@"{""games"":[{""url"":""game"",""white"":""invalid"",""black"":{}}]}")]
        [TestCase(@"{""games"":[{""url"":""game"",""white"":42,""black"":{}}]}")]
        [TestCase(@"{""games"":null}")]
        public async Task InvalidGamesNeverEnterTheCache(string malformed)
        {
            int calls = 0;
            var api = new ChessComClient((url, cached, token) =>
            {
                Assert.That(cached, Is.Null);
                return Task.FromResult(new Response
                {
                    Status = 200, CacheControl = "max-age=120",
                    Body = ++calls == 1 ? malformed : @"{""games"":[]}"
                });
            });
            await ExpectMalformed(api.GetDailyGamesAsync("test"));
            Assert.That(await api.GetDailyGamesAsync("test"), Is.Empty);
        }

        static async Task ExpectMalformed(Task request)
        {
            try { await request; Assert.Fail("Malformed data was accepted by " + request.GetType()); }
            catch (PubApiException error)
            {
                Assert.That(error.StatusCode, Is.EqualTo(200));
                Assert.That(error.InnerException, Is.InstanceOf<Newtonsoft.Json.JsonException>());
            }
        }

        [Test]
        public async Task NestedValidationErrorsAlsoUseThePublicExceptionType()
        {
            // A null player buried in one team must not leak a reflection exception
            // from a deserialization callback on the Unity Mono runtime.
            var api = new ChessComClient((url, cached, token) => Task.FromResult(new Response
            {
                Status = 200,
                Body = @"{""name"":""Match"",""teams"":{
                    ""team1"":{""name"":""East"",""players"":[null]},
                    ""team2"":{""name"":""West"",""players"":[]}
                }}"
            }));
            await ExpectMalformed(api.GetTeamMatchAsync(53));
        }

        [Test]
        public async Task CountryListsAreCachedIndependentlyAndIsolatedFromCallerEdits()
        {
            int calls = 0;
            var api = new ChessComClient((url, cached, token) =>
            {
                ++calls;
                return Task.FromResult(new Response
                {
                    Status = 200, CacheControl = "max-age=120",
                    Body = url.EndsWith("/clubs", StringComparison.Ordinal)
                        ? @"{""clubs"":[""original""]}" : @"{""players"":[]}"
                });
            });
            var urls = await api.GetCountryClubsAsync("de");
            urls[0] = "changed";
            Assert.That((await api.GetCountryPlayersAsync("DE")).Players, Is.Empty);
            Assert.That((await api.GetCountryClubsAsync("DE"))[0], Is.EqualTo("original"));
            Assert.That(calls, Is.EqualTo(2));
        }
    }
}
