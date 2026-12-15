using System;
using System.Threading.Tasks;
using NUnit.Framework;
#if UNITY_6000_3_OR_NEWER
using UnityEngine.Networking;
#endif

namespace ChessPubApi.Tests
{
    /// <summary>
    /// Simulate a CDN, a clock and a shared rate limit without sending traffic.
    /// Inspect real UnityWebRequest objects for request headers before they are sent.
    /// </summary>
    public sealed class HttpPolicyTests
    {
        const string Url = "https://api.chess.com/pub/player/example";
        const string Tag = "W/\"profile-v1\"";
        const string Modified = "Tuesday, 15-Dec-2026 03:03:10 GMT+0000";
        DateTimeOffset now;

        [SetUp]
        public void ResetClock() => now = new DateTimeOffset(2026, 12, 15, 4, 0, 0, TimeSpan.Zero);

        static Response Profile(string policy = "public, max-age=60") => new Response
        {
            Status = 200, Body = "{\"username\":\"Example\"}", CacheControl = policy,
            ETag = Tag, LastModified = Modified
        };

        static async Task<PubApiException> ExpectStatus(Task operation, long status)
        {
            try { await operation; }
            catch (PubApiException error)
            {
                Assert.That(error.StatusCode, Is.EqualTo(status));
                return error;
            }
            throw new AssertionException("Expected HTTP " + status);
        }

        [Test]
        public void NativeRequestEchoesBothValidatorsAndLimitsRedirects()
        {
            using var request = PubApiTransport.CreateRequest(Url, Profile());
            Assert.That(request.GetRequestHeader("If-None-Match"), Is.EqualTo(Tag));
            Assert.That(request.GetRequestHeader("If-Modified-Since"), Is.EqualTo(Modified));
            Assert.That(request.redirectLimit, Is.EqualTo(3));
#if UNITY_6000_3_OR_NEWER
            // Let the platform negotiate HTTP/2 or fall back to an earlier version.
            Assert.That(request.httpForcedVersion, Is.EqualTo(HttpForcedVersion.NotForced));
#endif
        }

        [Test]
        public void FirstRequestHasNoConditionalHeaders()
        {
            using var request = PubApiTransport.CreateRequest(Url, null);
            Assert.That(request.GetRequestHeader("If-Modified-Since"), Is.Null.Or.Empty);
            Assert.That(request.GetRequestHeader("If-None-Match"), Is.Null.Or.Empty);
        }

        [TestCase("public, MAX-AGE=60, must-revalidate")]
        [TestCase("public, max-age=60, must-revalidate")]
        [TestCase("public, max-age=60")]
        [TestCase("max-age=60")]
        public async Task CdnAgeAndTransitReduceRemainingLifetime(string policy)
        {
            int calls = 0;
            var api = new ChessComClient((url, cached, token) =>
            {
                ++calls;
                var response = Profile(policy);
                response.Age = "45";
                now = now.AddSeconds(2);
                return Task.FromResult(response);
            }, () => now);

            var first = await api.GetProfileAsync("example");
            now = now.AddSeconds(12);
            var second = await api.GetProfileAsync("example");
            Assert.That(calls, Is.EqualTo(1));
            Assert.That(second, Is.Not.SameAs(first));
            now = now.AddSeconds(1); // 45 seconds upstream + 2 in transit + 13 here.
            await api.GetProfileAsync("example");
            Assert.That(calls, Is.EqualTo(2));
        }

        [Test]
        public async Task OldDateCannotBeMadeFreshByAZeroAgeHeader()
        {
            int calls = 0;
            var api = new ChessComClient((url, cached, token) =>
            {
                ++calls;
                var response = Profile();
                response.Date = now.AddSeconds(-80).ToString("r");
                response.Age = "0";
                return Task.FromResult(response);
            }, () => now);
            await api.GetProfileAsync("example");
            await api.GetProfileAsync("example");
            Assert.That(calls, Is.EqualTo(2));
        }

        [TestCase("public, max-age=5", "45")]
        [TestCase("max-age=60", "invalid")]
        [TestCase("max-age=60", "9223372036854775807")]
        [TestCase("no-cache, max-age=60", null)]
        [TestCase("No-Cache, MAX-AGE=60", null)]
        [TestCase("max-age=0", null)]
        [TestCase(null, null)]
        public async Task StaleOrUncertainEntriesRequireValidation(string policy, string age)
        {
            int calls = 0;
            var api = new ChessComClient((url, cached, token) =>
            {
                if (++calls == 2)
                {
                    Assert.That(cached.ETag, Is.EqualTo(Tag));
                    Assert.That(cached.LastModified, Is.EqualTo(Modified));
                    return Task.FromResult(new Response { Status = 304 });
                }
                var response = Profile(policy);
                response.Age = age;
                return Task.FromResult(response);
            }, () => now);
            await api.GetProfileAsync("example");
            Assert.That((await api.GetProfileAsync("example")).Username, Is.EqualTo("Example"));
            Assert.That(calls, Is.EqualTo(2));
        }

        [TestCase("No-Store, Max-Age=60")]
        [TestCase("max-age=1, MAX-AGE=3600")]
        [TestCase("max-age=invalid")]
        public void UnusablePoliciesEvictEarlierVersions(string policy)
        {
            var cache = new ResponseCache();
            cache.Store("player", Profile(), now, now);
            cache.Store("player", Profile(policy), now, now);
            Assert.That(cache.Find("player", now, out _), Is.Null);
        }

        [Test]
        public async Task RevalidationUpdatesFreshnessAndRetainsMissingValidators()
        {
            int calls = 0;
            var api = new ChessComClient((url, cached, token) =>
            {
                switch (++calls)
                {
                    case 1: return Task.FromResult(Profile("max-age=0"));
                    case 2: return Task.FromResult(new Response
                    {
                        Status = 304, ETag = "\"v2\"", CacheControl = "max-age=30", Age = "10"
                    });
                    case 3:
                        Assert.That(cached.ETag, Is.EqualTo("\"v2\""));
                        Assert.That(cached.LastModified, Is.EqualTo(Modified));
                        return Task.FromResult(new Response { Status = 304, CacheControl = "no-store" });
                    default:
                        Assert.That(cached, Is.Null);
                        return Task.FromResult(Profile());
                }
            }, () => now);
            for (int i = 0; i < 2; i++) await api.GetProfileAsync("example");
            now = now.AddSeconds(19);
            Assert.That((await api.GetProfileAsync("example")).Username, Is.EqualTo("Example"));
            Assert.That(calls, Is.EqualTo(2));
            now = now.AddSeconds(1);
            await api.GetProfileAsync("example");
            await api.GetProfileAsync("example");
            Assert.That(calls, Is.EqualTo(4));
        }

        [Test]
        public async Task EntryWithoutValidatorsIsOnlyUsableWhileFresh()
        {
            int calls = 0;
            var api = new ChessComClient((url, cached, token) =>
            {
                Assert.That(cached, Is.Null);
                if (++calls == 2) return Task.FromResult(new Response { Status = 304 });
                var response = Profile();
                response.ETag = response.LastModified = null;
                return Task.FromResult(response);
            }, () => now);
            await api.GetProfileAsync("example");
            await api.GetProfileAsync("example");
            Assert.That(calls, Is.EqualTo(1));
            now = now.AddSeconds(60);
            await ExpectStatus(api.GetProfileAsync("example"), 304);
        }

        [TestCase(404)]
        [TestCase(410)]
        public async Task UnavailableResourceDropsItsValidators(int status)
        {
            int calls = 0;
            var api = new ChessComClient((url, cached, token) =>
            {
                if (++calls == 2) return Task.FromResult(new Response { Status = status });
                Assert.That(cached, Is.Null);
                return Task.FromResult(Profile("max-age=0"));
            }, () => now);
            await api.GetProfileAsync("example");
            await ExpectStatus(api.GetProfileAsync("example"), status);
            await api.GetProfileAsync("example");
        }

        [Test]
        public async Task RateLimitSharesCooldownButAllowsFreshHits()
        {
            var cooldown = new ChessComClient.Cooldown();
            int calls = 0;
            var first = new ChessComClient((url, cached, token) =>
            {
                ++calls;
                return Task.FromResult(Profile("max-age=120"));
            }, () => now, cooldown);
            var second = new ChessComClient((url, cached, token) =>
                Task.FromResult(new Response { Status = 429 }), () => now, cooldown);

            await first.GetProfileAsync("example");
            var limit = await ExpectStatus(second.GetStatsAsync("example"), 429);
            Assert.That(limit.RetryAfter, Is.EqualTo(TimeSpan.FromMinutes(1)));
            now = now.AddSeconds(59);
            await first.GetProfileAsync("example");
            var paused = await ExpectStatus(first.GetProfileAsync("other"), 429);
            Assert.That(paused.RetryAfter, Is.EqualTo(TimeSpan.FromSeconds(1)));
            Assert.That(calls, Is.EqualTo(1));
            now = now.AddSeconds(1);
            await first.GetProfileAsync("other");
            Assert.That(calls, Is.EqualTo(2));
        }

        [Test]
        public void LeastRecentlyUsedEntryIsEvictedWhenFull()
        {
            var cache = new ResponseCache();
            for (int i = 0; i < ResponseCache.MaxEntries; i++)
                cache.Store("player/" + i, Profile(), now, now);
            cache.Find("player/0", now, out _);
            cache.Store("player/new", Profile(), now, now);
            Assert.That(cache.Find("player/0", now, out _), Is.Not.Null);
            Assert.That(cache.Find("player/1", now, out _), Is.Null);
        }

        [Test]
        public void ArchiveBudgetPreventsUnboundedGrowth()
        {
            var cache = new ResponseCache();
            var big = Profile();
            big.Body = new string('a', ResponseCache.MaxCharacters);
            cache.Store("first", big, now, now);
            Assert.That(cache.Find("first", now, out _), Is.Not.Null);
            cache.Store("second", Profile(), now, now);
            Assert.That(cache.Find("first", now, out _), Is.Null);
        }
    }
}
