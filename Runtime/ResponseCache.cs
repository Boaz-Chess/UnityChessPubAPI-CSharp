using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http.Headers;

namespace ChessPubApi
{
    /// <summary>
    /// Small private cache for a single client. The caller holds the request gate while
    /// reading or updating this list. A normalized endpoint path identifies a resource.
    /// </summary>
    internal sealed class ResponseCache
    {
        // Bound memory across all endpoints, so one useful archive can exceed the old
        // per-entry limit without allowing a dozen large archives to accumulate.
        internal const int MaxCharacters = 2 * 1024 * 1024;
        internal const int MaxEntries = 12;
        readonly LinkedList<Entry> entries = new LinkedList<Entry>();
        int characters;

        sealed class Entry
        {
            internal string Path;
            internal Response Value;
            internal DateTimeOffset Received;
            internal TimeSpan RemainingLifetime;
        }

        // Lookups are linear over at most 12 entries. The first node is the most
        // recently used. Keep validators even when a body is too old to serve directly.
        internal Response Find(string path, DateTimeOffset now, out bool fresh)
        {
            fresh = false;
            for (var node = entries.First; node != null; node = node.Next)
            {
                var entry = node.Value;
                if (entry.Path != path) continue;
                var elapsed = now - entry.Received;
                fresh = elapsed >= TimeSpan.Zero && elapsed < entry.RemainingLifetime;
                entries.Remove(node);
                entries.AddFirst(node);
                return entry.Value;
            }
            return null;
        }

        internal void Remove(string path)
        {
            for (var node = entries.First; node != null; node = node.Next)
            {
                if (node.Value.Path != path) continue;
                characters -= node.Value.Value.Body.Length;
                entries.Remove(node);
                return;
            }
        }

        internal void Store(string path, Response response, DateTimeOffset sent, DateTimeOffset received)
        {
            // Even an uncacheable replacement invalidates the previous version.
            Remove(path);
            if (response.Body.Length > MaxCharacters) return;

            CacheControlHeaderValue policy = null;
            if (!string.IsNullOrEmpty(response.CacheControl))
            {
                // Some Unity Mono profiles compare directive names case-sensitively.
                // Normalize a parsing copy only. We consume flags and numeric ages,
                // never the values of third-party extensions or case-sensitive ETags.
                var directives = response.CacheControl.ToLowerInvariant();
                if (!CacheControlHeaderValue.TryParse(directives, out policy) || policy.NoStore)
                    return;
                // The framework accepts duplicate lifetimes and silently uses the last.
                // Reject ambiguous freshness instead of risking reuse for too long.
                if (directives.IndexOf("max-age", StringComparison.Ordinal) !=
                    directives.LastIndexOf("max-age", StringComparison.Ordinal))
                    return;
            }

            var lifetime = Remaining(policy, response, sent, received);
            if (lifetime <= TimeSpan.Zero && !response.HasValidator) return;

            while (entries.Count >= MaxEntries || characters + response.Body.Length > MaxCharacters)
            {
                characters -= entries.Last.Value.Value.Body.Length;
                entries.RemoveLast();
            }

            entries.AddFirst(new Entry
            {
                Path = path, Value = response, Received = received, RemainingLifetime = lifetime
            });
            characters += response.Body.Length;
        }

        // RFC 9111 section 4.2.3. A CDN hit may already be older than max-age.
        // Age accounts for upstream caches. Date accounts for apparent age, and
        // response delay covers the time in transit. Never extend an expired entry.
        static TimeSpan Remaining(CacheControlHeaderValue policy, Response response,
            DateTimeOffset sent, DateTimeOffset received)
        {
            if (policy?.MaxAge == null || policy.NoCache || received < sent)
                return TimeSpan.Zero;

            long age = 0;
            if (response.Age != null && !long.TryParse(response.Age.Trim(), NumberStyles.None,
                    CultureInfo.InvariantCulture, out age))
                return TimeSpan.Zero;

            double initialAge = age + (received - sent).TotalSeconds;
            if (DateTimeOffset.TryParseExact(response.Date, "r", CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal, out var date))
                initialAge = Math.Max(initialAge, (received - date).TotalSeconds);

            // Compare before converting to TimeSpan so a huge Age cannot overflow.
            var seconds = policy.MaxAge.Value.TotalSeconds - initialAge;
            return seconds > 0 ? TimeSpan.FromSeconds(seconds) : TimeSpan.Zero;
        }
    }
}
