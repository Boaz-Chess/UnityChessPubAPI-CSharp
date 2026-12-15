using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace ChessPubApi.Editor
{
    /// <summary>On-demand browser for profiles and finished games. Never modifies a scene or a save.</summary>
    /// <remarks>
    /// Unity redraws this window many times per second. Only explicit button clicks
    /// initiate network activity. The visible player and archive stay in memory.
    /// </remarks>
    internal sealed class PlayerExplorer : EditorWindow
    {
        readonly ChessComClient client = new ChessComClient();
        CancellationTokenSource pending;
        string username = "";
        string status;
        bool failed;
        PlayerProfile profile;
        PlayerStats stats;
        ArchiveMonth[] months;
        string[] monthLabels;
        int monthIndex;
        ArchivedGame[] games;
        string[] gameLabels;
        int gameIndex;
        Vector2 scroll;

        [MenuItem("Tools/Chess PubAPI/Player Explorer")]
        static void Open()
        {
            var window = GetWindow<PlayerExplorer>("Player Explorer");
            window.minSize = new Vector2(340, 280);
        }

        // Closing the window or reloading scripts should free the shared request slot.
        // Run owns disposal once the cancelled operation finishes.
        void OnDisable() => pending?.Cancel();

        void OnGUI()
        {
            // Scoped layout groups remain balanced on early returns, including the
            // partially loaded state between the profile, ratings and archive calls.
            using var padding = new EditorGUILayout.VerticalScope(EditorStyles.inspectorDefaultMargins);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Public player lookup", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Independent tool. Not affiliated with Chess.com.", EditorStyles.wordWrappedMiniLabel);
            using (new EditorGUILayout.HorizontalScope())
            using (new EditorGUI.DisabledScope(pending != null))
            {
                username = EditorGUILayout.TextField(username);
                using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(username)))
                    if (GUILayout.Button("Look up", GUILayout.Width(82)))
                        Run("Loading profile, ratings and archive dates…", LookupAsync);
            }

            if (!string.IsNullOrEmpty(status))
                EditorGUILayout.HelpBox(status, failed ? MessageType.Warning : MessageType.Info);
            if (pending != null && GUILayout.Button("Cancel")) pending.Cancel();
            if (profile == null) return;

            using var view = new EditorGUILayout.ScrollViewScope(scroll);
            scroll = view.scrollPosition;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"{profile.Title} {profile.Username}".Trim(), EditorStyles.boldLabel);
            if (stats != null)
            {
                EditorGUILayout.LabelField("Time control", "Rating  ·  Wins / Draws / Losses", EditorStyles.miniBoldLabel);
                Rating("Rapid", stats.Rapid);
                Rating("Blitz", stats.Blitz);
                Rating("Bullet", stats.Bullet);
                Rating("Daily", stats.Daily);
            }
            if (months == null) return;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Completed games", EditorStyles.boldLabel);
            if (months.Length == 0)
            {
                EditorGUILayout.LabelField("No public game archives.");
                return;
            }

            using (new EditorGUI.DisabledScope(pending != null))
            using (new EditorGUILayout.HorizontalScope())
            {
                // A month can contain a large archive. Changing the selection only
                // clears the previous result. The load button opts into the download.
                int selected = EditorGUILayout.Popup(monthIndex, monthLabels);
                if (selected != monthIndex)
                {
                    games = null;
                    monthIndex = selected;
                    status = null;
                }
                if (GUILayout.Button("Load month", GUILayout.Width(104)))
                    Run("Loading completed games…", LoadGamesAsync);
            }

            if (games == null) return;
            if (games.Length == 0)
            {
                EditorGUILayout.LabelField("No games in this archive.");
                return;
            }
            gameIndex = EditorGUILayout.Popup(gameIndex, gameLabels);
            var game = games[gameIndex];
            EditorGUILayout.LabelField("Rules", $"{game.Rules}  ·  {game.TimeControl}  ·  {(game.Rated ? "Rated" : "Unrated")}");
            EditorGUILayout.LabelField("White", Describe(game.White));
            EditorGUILayout.LabelField("Black", Describe(game.Black));
            using (new EditorGUILayout.HorizontalScope())
            {
                CopyButton("Copy game PGN", game.Pgn);
                CopyButton("Copy final FEN", game.Fen);
            }
        }

        // Clipboard changes require an explicit click. Missing notation disables
        // the corresponding button so it cannot overwrite a useful clipboard value.
        static void CopyButton(string label, string value)
        {
            using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(value)))
                if (GUILayout.Button(label)) EditorGUIUtility.systemCopyBuffer = value;
        }

        static string Describe(GamePlayer player) =>
            $"{player.Username}  {player.Rating}  ·  {player.Result}";

        static void Rating(string label, RatingStats rating)
        {
            // A player can have a record with no published rating or the reverse.
            // A dash distinguishes an unavailable rating from a genuine numeric value.
            var record = rating?.Record;
            string score = rating?.Last?.Rating?.ToString() ?? "—";
            if (record != null) score += $"  ·  {record.Wins} / {record.Draws} / {record.Losses}";
            EditorGUILayout.LabelField(label, score);
        }

        async Task LookupAsync(CancellationToken token)
        {
            // Clear the old player's state before the first await. A failed follow-up
            // may leave a valid profile visible but cannot show another player's games.
            profile = null;
            stats = null;
            months = null;
            games = null;
            profile = await client.GetProfileAsync(username, token);
            // Use the canonical username from the profile for all subsequent calls.
            // A user may have typed different text in the search box since looking up.
            stats = await client.GetStatsAsync(profile.Username, token);
            months = await client.GetArchivesAsync(profile.Username, token);
            // The API returns the earliest month first. Offer the newest one by default.
            // Unity interprets slashes as submenu separators, so use dashes in labels.
            Array.Reverse(months);
            monthLabels = Array.ConvertAll(months, month => month.ToString().Replace('/', '-'));
            monthIndex = 0;
        }

        async Task LoadGamesAsync(CancellationToken token)
        {
            games = null;
            var month = months[monthIndex];
            var archive = await client.GetGamesAsync(profile.Username, month.Year, month.Month, token);
            // Order games by completion time independently of the source array order.
            // Build the dropdown labels once instead of formatting dates on every repaint.
            Array.Sort(archive, (a, b) => b.EndTime.CompareTo(a.EndTime));
            gameLabels = Array.ConvertAll(archive, game =>
                $"{DateTimeOffset.FromUnixTimeSeconds(game.EndTime):dd HH:mm} UTC   {game.White.Username} – {game.Black.Username}   {game.TimeClass}");
            gameIndex = 0;
            games = archive;
        }

        // IMGUI event handlers cannot await a Task. Keep async void at this boundary,
        // handle failures here, and let all request methods return awaitable tasks.
        async void Run(string message, Func<CancellationToken, Task> action)
        {
            using var source = new CancellationTokenSource();
            pending = source;
            status = message;
            failed = false;
            try
            {
                await action(source.Token);
                status = null;
            }
            catch (OperationCanceledException) { status = "Lookup cancelled."; }
            catch (Exception error)
            {
                failed = true;
                status = error switch
                {
                    PubApiException e when e.StatusCode == 404 =>
                        "Player or archive unavailable. Check the username and try again.",
                    PubApiException e when e.StatusCode == 410 =>
                        "This player or archive is permanently unavailable.",
                    PubApiException e when e.StatusCode == 429 =>
                        $"Rate limit reached. Try again in {Math.Ceiling(e.RetryAfter?.TotalSeconds ?? 60)} seconds.",
                    _ => error.Message
                };
            }
            finally
            {
                pending = null;
                // A cancelled request can complete after Unity has destroyed the window.
                if (this) Repaint();
            }
        }
    }
}
