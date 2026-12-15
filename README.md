# 👷 UNDER CONSTRUCTION

## Chess PubAPI for Unity

Look up a player's public ratings, browse finished games and copy a PGN or final FEN from the Unity Editor. The same C# client works in game scripts. No API key, password or server is needed.

**This is an independent project by Boaz Chess. It is not affiliated with or endorsed by Chess.com.**

## Install

In Unity 6, open **Window → Package Manager** and select **+ → Install package from Git URL**. Paste this versioned URL.

```text
https://github.com/Boaz-Chess/UnityChessPubAPI-CSharp.git#v0.1.1
```

Unity resolves the web request module and its Newtonsoft JSON package automatically. If your scripts have an assembly definition, add a reference to `ChessPubApi`.

## Explore a player

1. Open **Tools → Chess PubAPI → Player Explorer**.
2. Enter a public username such as `erik` and select **Look up**. The window shows ratings and available archive months.
3. Pick a month and select **Load month**. Choose a game to copy its PGN move record or final FEN position. Check the rules before loading a position into a standard chess engine.

Lookups contact Chess.com only when requested. An archive can contain hundreds of games. The explorer keeps results in memory and leaves the scene and project assets untouched.

## Use the runtime client

Import **Player Ratings** from the package's **Samples** tab and attach the script to a GameObject. Enter a username in the Inspector, start Play mode and check the Console.

Here is how to load a player's most recent available month from your own script.

```csharp
using System.Threading;
using System.Threading.Tasks;
using ChessPubApi;

public sealed class GameArchive
{
    readonly ChessComClient client = new ChessComClient();

    public async Task<ArchivedGame[]> LatestAsync(string username, CancellationToken token)
    {
        var months = await client.GetArchivesAsync(username, token);
        if (months.Length == 0) return System.Array.Empty<ArchivedGame>();

        var latest = months[months.Length - 1];
        return await client.GetGamesAsync(username, latest.Year, latest.Month, token);
    }
}
```

Call from Unity's main thread. Pass a MonoBehaviour's `destroyCancellationToken` to stop a pending lookup when its owner is destroyed. All methods accept an optional final `CancellationToken`.

| Method | Result |
| --- | --- |
| `GetProfileAsync(username)` | Public username, profile URL, title and other profile fields |
| `GetStatsAsync(username)` | Rapid, blitz, bullet, daily and daily Chess960 ratings and records |
| `GetArchivesAsync(username)` | Available months in API order, oldest first |
| `GetGamesAsync(username, year, month)` | Completed games, players, results, time controls, rules, PGN and final FEN |
| `GetPgnAsync(username, year, month)` | Multi-game PGN text for the month |
| `GetDailyPuzzleAsync()` and `GetRandomPuzzleAsync()` | Puzzle title, source URL, FEN and PGN |

Some fields are optional. For example, `stats.Blitz?.Last?.Rating` is null when the player has no published blitz rating. Timestamps use Unix seconds. The client leaves PGN interpretation and move legality to the consuming app.

## Network behavior

Reuse one client for repeated lookups. Each client keeps up to 12 responses in memory with a combined limit of 2,097,152 characters. It evicts the least recently used entries first. Larger single responses are returned without being retained.

### Freshness and revalidation

While a response is fresh under `Cache-Control: max-age`, another lookup reads the stored body without contacting Chess.com. The client counts the age reported by the CDN, the response date and time in transit. For example, a five-second lifetime is already exhausted if the CDN reports `Age: 45`. CDN labels such as HIT, MISS, EXPIRED and REVALIDATED are diagnostic and do not set a lifetime.

Once stale, native builds and the Editor send the original `ETag` as `If-None-Match` and `Last-Modified` as `If-Modified-Since` when available. Without a validator the client requests a full response. `no-cache` requires validation before reuse and `no-store` prevents retention. Web builds leave conditional request headers to the browser.

| HTTP code | Client behavior |
| --- | --- |
| 200 | Decode the new body and cache it if eligible. |
| 301 | Unity follows redirects with a limit of three on native targets. Browser redirect policies apply on the web. |
| 304 | Reuse the validated body and update its cache metadata. A 304 without a matching cached response raises an error. |
| 404 | Drop the cached entry. Check the username, date or availability. |
| 410 | Drop the cached entry. The resource is permanently unavailable. |
| 429 | Pause network requests across clients until `Retry-After` expires. The fallback is one minute. Fresh local reads still work. |

Calls have a 20-second request timeout and no automatic retries. Invalid inputs raise `ArgumentException` and cancellation raises `OperationCanceledException`. Catch `PubApiException` for HTTP errors, transport failures and unexpected JSON. Use `StatusCode` and `RetryAfter` to decide what to show the user.

### Compression and HTTP versions

Unity sets [Accept-Encoding](https://docs.unity3d.com/6000.5/Documentation/ScriptReference/Networking.UnityWebRequest.SetRequestHeader.html) for supported encodings and decodes gzip responses. Compression depends on the platform and server. Default [HTTP version negotiation](https://docs.unity.com/en-us/engine/6000.5/script-reference/unityengine/networking/unitywebrequest/httpforcedversion) allows HTTP/2 where supported and HTTP/1.1 fallback. Requests remain serial across clients to respect [Chess.com's PubAPI guidance](https://support.chess.com/en/articles/9650547-what-is-the-pubapi-and-how-do-i-use-it).

Published data can lag behind the site. A username lookup cannot verify account ownership, sign a player in or submit moves.

## Data and attribution

The [MIT license](LICENSE.md) covers this code. Follow [Chess.com's API and brand guidance](https://support.chess.com/en/articles/9650547-what-is-the-pubapi-and-how-do-i-use-it) when building a product with the data. State clearly that your app is independent of Chess.com. If you publish a puzzle, give Chess.com visible credit with a text link to the puzzle's own `Url`, as described in the [endpoint documentation](https://www.chess.com/news/view/published-data-api).

## Run the offline tests

Install the Unity Test Framework in a Unity 6 test project. Add `"testables": ["com.boazchess.chess-pub-api"]` alongside `dependencies` in the project's `Packages/manifest.json`. Open **Window → General → Test Runner → EditMode** and run `ChessPubApi.Tests`. Tests use synthetic responses and make no network requests.
