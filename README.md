# 👷 UNDER CONSTRUCTION

## Chess PubAPI for Unity

Read public games, ratings, club rosters, tournaments, team matches, country lists and puzzles from Unity scripts. The included Player Explorer lets you browse completed games and copy a PGN or final FEN from the Editor. No API key, password or server is needed.

**This is an independent project by Boaz Chess. It is not affiliated with or endorsed by Chess.com.**

## Install

In Unity 6, open **Window → Package Manager** and select **+ → Install package from Git URL**. Paste this versioned URL.

```text
https://github.com/Boaz-Chess/UnityChessPubAPI-CSharp.git#v0.2.1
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

### FIDE and puzzle statistics

One call to `GetStatsAsync` returns the available game ratings, FIDE value, tactics records and Puzzle Rush results. Each category can appear independently.

```csharp
var stats = await client.GetStatsAsync(username, token);
int? fide = stats.Fide;
int? highest = stats.Tactics?.Highest?.Rating;
long? highestAt = stats.Tactics?.Highest?.Date;
int? lowest = stats.Tactics?.Lowest?.Rating;
var daily = stats.PuzzleRush?.Daily;
var best = stats.PuzzleRush?.Best;
int? bestScore = best?.Score;
int? attempts = best?.TotalAttempts;
```

- `Fide` preserves the integer reported by Chess.com, including zero. Only present a positive value as an established rating. `GetProfileAsync` also exposes its own optional `Fide` field.
- Tactics entries contain a rating and a date in Unix seconds when available. High and low records can match. Neither should be used as a current rating.
- A missing `puzzle_rush` field yields a null `PuzzleRush`. An empty object yields a result with null `Daily` and `Best` entries. A published score of zero is a real numeric value.

## Postman coverage

The runtime covers all 21 requests to `https://api.chess.com/pub/` in [Chess.com's Postman collection](https://www.chess.com/postman/collection-dev.json). The collection's point-system example targets a development server and is excluded. The client also supports the [documented random puzzle](https://www.chess.com/news/view/published-data-api) outside that collection.

Each row gives a GET path relative to the public API root and the value returned after `await`. The client never follows links in a response automatically.

| Public path | Client method | Result |
| --- | --- | --- |
| `player/{user}` | `GetProfileAsync(username)` | `PlayerProfile` |
| `player/{user}/stats` | `GetStatsAsync(username)` | `PlayerStats` |
| `player/{user}/games` | `GetDailyGamesAsync(username)` | `GameDetails[]` |
| `player/{user}/games/to-move` | `GetGamesToMoveAsync(username)` | `DailyGameAction[]` |
| `player/{user}/games/archives` | `GetArchivesAsync(username)` | `ArchiveMonth[]` |
| `player/{user}/games/{year}/{month}` | `GetGamesAsync(username, year, month)` | `ArchivedGame[]` |
| `player/{user}/games/{year}/{month}/pgn` | `GetPgnAsync(username, year, month)` | Multi-game PGN text |
| `player/{user}/clubs` | `GetPlayerClubsAsync(username)` | `ClubMembership[]` |
| `player/{user}/tournaments` | `GetPlayerTournamentsAsync(username)` | `PlayerTournaments` |
| `titled/{title}` | `GetTitledPlayersAsync(title)` | Username strings |
| `club/{club}` | `GetClubAsync(clubSlug)` | `ClubProfile` |
| `club/{club}/members` | `GetClubMembersAsync(clubSlug)` | `ClubMembers` |
| `tournament/{event}` | `GetTournamentAsync(tournamentSlug)` | `TournamentInfo` |
| `tournament/{event}/{round}` | `GetTournamentRoundAsync(tournamentSlug, round)` | `TournamentRound` |
| `tournament/{event}/{round}/{group}` | `GetTournamentGroupAsync(tournamentSlug, round, group)` | `TournamentGroup` |
| `match/{id}` | `GetTeamMatchAsync(matchId)` | `TeamMatch` |
| `match/{id}/{board}` | `GetTeamMatchBoardAsync(matchId, board)` | `TeamMatchBoard` |
| `country/{code}` | `GetCountryAsync(countryCode)` | `CountryProfile` |
| `country/{code}/players` | `GetCountryPlayersAsync(countryCode)` | `CountryPlayers` with any coverage note |
| `country/{code}/clubs` | `GetCountryClubsAsync(countryCode)` | Club URL strings |
| `puzzle` | `GetDailyPuzzleAsync()` | `Puzzle` |
| `puzzle/random` | `GetRandomPuzzleAsync()` | `Puzzle` |

### Example lookups

Pass short identifiers for clubs and tournaments. Keep leading hyphens in event names. Rounds, groups and boards start at 1. These calls can run inside an async method with a cancellation token.

```csharp
var client = new ChessComClient();
var members = await client.GetClubMembersAsync("pro-chess-league-late-qualifier", token);
var group = await client.GetTournamentGroupAsync("-33rd-chesscom-quick-knockouts-1401-1600", 1, 1, token);
var board = await client.GetTeamMatchBoardAsync(53, 1, token);
var germany = await client.GetCountryPlayersAsync("DE", token);
```

- For Daily games, `GameDetails.White` and `Black` accept the service's profile links and scored player objects. Active games can lack ratings, results and an end time.
- `GetGamesToMoveAsync` can include draw offers on the other player's turn. A zero deadline does not necessarily mean a game has expired.
- Club activity groups can lag behind visits. Country lists can be incomplete. Check `CountryPlayers.Comment` when presenting results.
- Use `TeamMatchBoard.BoardScores` by username. A player may play both colors on the same board, and scores can include half-points.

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

[Endpoint tests](Tests/Editor/CommunityEndpointTests.cs) check the request paths and response models. [Validation tests](Tests/Editor/CommunityValidationTests.cs) cover input handling, invalid payloads, cancellation and cache isolation. The examples above make live requests only when you run them yourself.

[Player statistics tests](Tests/Editor/PlayerStatsTests.cs) cover populated, empty, partial and malformed responses, including FIDE values, tactics timestamps and Puzzle Rush scores.
