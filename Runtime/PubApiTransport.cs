using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace ChessPubApi
{
    /// <summary>A transport, HTTP or response-format error encountered while reading the PubAPI.</summary>
    /// <remarks>
    /// Use the status and retry interval for recovery. Do not parse the human-readable message.
    /// A decoding error can have HTTP status 200 and a JSON exception as its inner exception.
    /// </remarks>
    public sealed class PubApiException : Exception
    {
        /// <summary>HTTP response code, or zero if no HTTP response was received.</summary>
        public long StatusCode { get; }
        /// <summary>Server-requested delay, or remaining local cooldown. Null if the delay is unknown.</summary>
        public TimeSpan? RetryAfter { get; }

        internal PubApiException(string message, long statusCode, TimeSpan? retryAfter = null, Exception inner = null)
            : base(message, inner)
        {
            StatusCode = statusCode;
            RetryAfter = retryAfter;
        }
    }

    // Store plain values only. A response used for conditional GETs must remain usable
    // after its UnityWebRequest and download handler have been disposed.
    internal sealed class Response
    {
        internal long Status;
        internal string Body;
        internal string ETag;
        internal string LastModified;
        internal string RetryAfter;
        internal bool NoStore;
    }

    internal static class PubApiTransport
    {
        // One HTTP attempt. The client owns queueing, cache policy and JSON decoding.
        // The caller builds every URL from the fixed PubAPI root and validated segments.
        internal static async Task<Response> GetAsync(string url, Response cached, CancellationToken token)
        {
            using var request = UnityWebRequest.Get(url);
            request.timeout = 20;
            request.redirectLimit = 3;
            // Browsers own the User-Agent and manage cross-origin cache headers.
            // In native players and the Editor, identify the library and send validators.
#if !UNITY_WEBGL || UNITY_EDITOR
            request.SetRequestHeader("User-Agent",
                "UnityChessPubAPI-CSharp/0.1.0 (+https://github.com/Boaz-Chess/UnityChessPubAPI-CSharp)");
            if (!string.IsNullOrEmpty(cached?.ETag))
                request.SetRequestHeader("If-None-Match", cached.ETag);
            if (!string.IsNullOrEmpty(cached?.LastModified))
                request.SetRequestHeader("If-Modified-Since", cached.LastModified);
#endif
            token.ThrowIfCancellationRequested();
            // Abort the in-flight download as well as cancelling the managed task.
            // Dispose the registration before the request so a later cancellation cannot
            // call Abort on a disposed Unity object. Recheck before interpreting errors.
            var operation = request.SendWebRequest();
            using (token.Register(request.Abort))
                await Awaitable.FromAsyncOperation(operation);
            token.ThrowIfCancellationRequested();

            // Keep HTTP status errors separate from network failures. For example, a
            // 429 can carry Retry-After and a 304 can complete without a response body.
            long status = request.responseCode;
            if (request.result == UnityWebRequest.Result.ConnectionError ||
                request.result == UnityWebRequest.Result.DataProcessingError)
                throw new PubApiException(request.error ?? "Could not read the PubAPI response.", status);

            return new Response
            {
                Status = status,
                Body = status == 200 ? request.downloadHandler.text : null,
                ETag = request.GetResponseHeader("ETag"),
                LastModified = request.GetResponseHeader("Last-Modified"),
                RetryAfter = request.GetResponseHeader("Retry-After"),
                NoStore = request.GetResponseHeader("Cache-Control")?.IndexOf(
                    "no-store", StringComparison.OrdinalIgnoreCase) >= 0
            };
        }

        // Retry-After permits either a delay in seconds or an HTTP date in GMT.
        // Inject the clock for deterministic tests and clamp past dates to zero.
        internal static TimeSpan? ParseRetryAfter(string value, DateTimeOffset now)
        {
            if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int seconds))
                return TimeSpan.FromSeconds(seconds);
            if (DateTimeOffset.TryParseExact(value, "r", CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal, out var until))
                return until > now ? until - now : TimeSpan.Zero;
            return null;
        }
    }
}
