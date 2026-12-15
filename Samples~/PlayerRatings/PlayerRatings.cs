using System;
using ChessPubApi;
using UnityEngine;

/// <summary>
/// Attach this sample to a GameObject and enter a public username in the Inspector.
/// It makes one stats request on startup and writes the rapid rating to the Console.
/// </summary>
public sealed class PlayerRatings : MonoBehaviour
{
    [SerializeField] string username = "erik";
    // A reusable client can validate earlier responses if a refresh button is added.
    readonly ChessComClient client = new ChessComClient();

    // Unity calls Start on the main thread. Await the request instead of blocking
    // that thread, since Unity needs it to process network completion events.
    async void Start()
    {
        try
        {
            // Stop waiting if the scene unloads. A lifetime token also covers time
            // spent queued behind other lookups from this or another component.
            var stats = await client.GetStatsAsync(username, destroyCancellationToken);
            // Chess.com can omit an entire category for a player who has never tried it.
            string rapid = stats.Rapid?.Last?.Rating?.ToString() ?? "unrated";
            Debug.Log($"{username} • Rapid {rapid} • Independent sample, not affiliated with Chess.com.");
        }
        // Destruction is a normal exit. Only report actual request and input failures.
        catch (OperationCanceledException) { }
        catch (PubApiException error) { Debug.LogWarning(error.Message); }
        catch (ArgumentException error) { Debug.LogWarning(error.Message); }
    }
}
