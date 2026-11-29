using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Components.WebAssembly.Http;
using RepCity.Models;

namespace RepCity.Services;

public sealed class SyncConfig
{
    /// <summary>"owner/repo" — a PRIVATE repo used only for this data.</summary>
    public string Repo { get; set; } = "";

    /// <summary>Fine-grained token limited to that repo (Contents: read &amp; write). Stays on this device; never exported.</summary>
    public string Token { get; set; } = "";

    public string Path { get; set; } = "repcity-save.json";
    public DateTime? LastSyncUtc { get; set; }
    public string? LastError { get; set; }
}

/// <summary>
/// Keeps your data in a JSON file in your own private GitHub repo, so every device has the same progress
/// and you always have an off-device backup. Merges instead of overwriting:
/// workouts and tests are combined by id, deletions carry over, and the most recently changed profile wins.
/// </summary>
public sealed class SyncService(GameState game, StorageService storage)
{
    private const string ConfigKey = "repcity.sync";
    private static readonly HttpClient Http = new();
    private static readonly JsonSerializerOptions ConfigJson = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    private CancellationTokenSource? _debounce;
    private bool _initialized;

    public SyncConfig? Config { get; private set; }
    public bool Busy { get; private set; }
    public bool Enabled => Config is { Repo.Length: > 0, Token.Length: > 0 };
    public event Action? Changed;

    public async Task InitAsync()
    {
        if (_initialized) return;
        _initialized = true;
        try
        {
            var raw = await storage.GetRawAsync(ConfigKey);
            if (!string.IsNullOrWhiteSpace(raw)) Config = JsonSerializer.Deserialize<SyncConfig>(raw, ConfigJson);
        }
        catch
        {
            Config = null;
        }

        game.LastSyncUtc = Config?.LastSyncUtc;
        game.Saved += Schedule;
        if (Enabled) _ = SyncNow();
    }

    /// <summary>Checks access, saves the settings and runs a first sync. Returns an error message or null.</summary>
    public async Task<string?> Connect(string repo, string token)
    {
        repo = repo.Trim().Trim('/');
        if (repo.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase)) repo = repo[19..];
        token = token.Trim();
        if (repo.Count(c => c == '/') != 1) return "Use the format owner/repo, e.g. ghost/repcity-data.";
        if (token.Length < 20) return "That doesn't look like a GitHub token.";

        using var request = Request(HttpMethod.Get, $"https://api.github.com/repos/{repo}", token);
        try
        {
            using var response = await Http.SendAsync(request);
            if (response.StatusCode == HttpStatusCode.Unauthorized) return "GitHub rejected the token (expired or mistyped).";
            if (response.StatusCode == HttpStatusCode.NotFound) return "Repo not found — check the name and that the token was given access to it.";
            if (!response.IsSuccessStatusCode) return $"GitHub said {(int)response.StatusCode}.";

            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            if (doc.RootElement.TryGetProperty("private", out var priv) && priv.ValueKind == JsonValueKind.False)
                return "That repo is public — use a PRIVATE repo so your data isn't visible to everyone.";
        }
        catch (Exception ex)
        {
            return $"Couldn't reach GitHub ({ex.Message}). Are you online?";
        }

        Config = new SyncConfig { Repo = repo, Token = token };
        await SaveConfig();
        await SyncNow();
        return Config?.LastError;
    }

    public async Task Disconnect()
    {
        Config = null;
        game.LastSyncUtc = null;
        await storage.SetRawAsync(ConfigKey, null);
        Changed?.Invoke();
    }

    /// <summary>Debounced sync a few seconds after data changes.</summary>
    private void Schedule()
    {
        if (!Enabled) return;
        _debounce?.Cancel();
        _debounce = new CancellationTokenSource();
        _ = DelayedSync(_debounce.Token);
    }

    private async Task DelayedSync(CancellationToken token)
    {
        try
        {
            await Task.Delay(4000, token);
            await SyncNow();
        }
        catch (OperationCanceledException)
        {
        }
    }

    /// <summary>Pull → merge → push. Safe to call any time; does nothing when sync isn't set up.</summary>
    public async Task SyncNow()
    {
        if (!Enabled || Busy) return;
        Busy = true;
        Changed?.Invoke();
        try
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                var (remote, sha) = await Pull();
                var merged = remote is null ? game.Data.ForSync() : SyncMerge.Merge(game.Data, remote);

                string mergedJson = StorageService.Serialize(merged.ForSync());
                string? remoteJson = remote is null ? null : StorageService.Serialize(remote.ForSync());

                if (remote is not null)
                    await game.ReplaceFromSync(merged);

                if (mergedJson == remoteJson) break; // already up to date

                var status = await Push(mergedJson, sha);
                if (status is HttpStatusCode.Conflict or HttpStatusCode.UnprocessableEntity && attempt == 0)
                    continue; // someone else wrote in between — pull & merge again
                if (status is not (HttpStatusCode.OK or HttpStatusCode.Created))
                    throw new InvalidOperationException(Describe(status));
                break;
            }

            Config!.LastSyncUtc = DateTime.UtcNow;
            Config.LastError = null;
            game.LastSyncUtc = Config.LastSyncUtc;
        }
        catch (HttpRequestException)
        {
            if (Config is not null) Config.LastError = "Offline — will sync next time you're connected.";
        }
        catch (Exception ex)
        {
            if (Config is not null) Config.LastError = ex.Message;
        }
        finally
        {
            Busy = false;
            if (Config is not null) await SaveConfig();
            Changed?.Invoke();
        }
    }

    // ── GitHub contents API ──────────────────────────────────────────

    private string FileUrl => $"https://api.github.com/repos/{Config!.Repo}/contents/{Uri.EscapeDataString(Config.Path)}";

    private async Task<(SaveData? Data, string? Sha)> Pull()
    {
        using var request = Request(HttpMethod.Get, FileUrl, Config!.Token);
        using var response = await Http.SendAsync(request);
        if (response.StatusCode == HttpStatusCode.NotFound) return (null, null); // first sync: file doesn't exist yet
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException(Describe(response.StatusCode));

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = doc.RootElement;
        string sha = root.GetProperty("sha").GetString() ?? "";
        string content = root.TryGetProperty("content", out var c) ? c.GetString() ?? "" : "";

        string json;
        if (string.IsNullOrWhiteSpace(content))
        {
            // files over 1 MB come without inline content — fetch the raw bytes instead
            using var rawRequest = Request(HttpMethod.Get, FileUrl, Config.Token, "application/vnd.github.raw+json");
            using var rawResponse = await Http.SendAsync(rawRequest);
            json = await rawResponse.Content.ReadAsStringAsync();
        }
        else
        {
            json = Encoding.UTF8.GetString(Convert.FromBase64String(content));
        }

        var data = StorageService.TryParse(json)
                   ?? throw new InvalidOperationException("The synced file couldn't be read. It was left untouched.");
        return (data, sha);
    }

    private async Task<HttpStatusCode> Push(string json, string? sha)
    {
        var body = new Dictionary<string, string>
        {
            ["message"] = $"Rep City sync {DateTime.Now:yyyy-MM-dd HH:mm}",
            ["content"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(json)),
        };
        if (sha is not null) body["sha"] = sha;

        using var request = Request(HttpMethod.Put, FileUrl, Config!.Token);
        request.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        using var response = await Http.SendAsync(request);
        return response.StatusCode;
    }

    private static HttpRequestMessage Request(HttpMethod method, string url, string token, string accept = "application/vnd.github+json")
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(accept));
        request.SetBrowserRequestCache(BrowserRequestCache.NoStore);
        return request;
    }

    private static string Describe(HttpStatusCode status) => status switch
    {
        HttpStatusCode.Unauthorized => "GitHub rejected the token — it may have expired. Reconnect with a new one.",
        HttpStatusCode.Forbidden => "The token can't write to that repo. Give it Contents: Read and write.",
        HttpStatusCode.NotFound => "Repo not found or the token has no access to it.",
        _ => $"GitHub returned {(int)status}."
    };

    private async Task SaveConfig() =>
        await storage.SetRawAsync(ConfigKey, JsonSerializer.Serialize(Config, ConfigJson));
}

/// <summary>Combines two copies of the save without losing workouts from either device.</summary>
public static class SyncMerge
{
    public static SaveData Merge(SaveData local, SaveData remote)
    {
        var deleted = local.DeletedSessionIds.Union(remote.DeletedSessionIds).ToHashSet();

        var sessions = local.Sessions.Concat(remote.Sessions)
            .Where(s => !deleted.Contains(s.Id))
            .GroupBy(s => s.Id)
            .Select(g => g.First())
            .OrderBy(s => s.Date)
            .ToList();

        var tests = local.Tests.Concat(remote.Tests)
            .GroupBy(t => t.Id)
            .Select(g => g.First())
            .OrderBy(t => t.Date)
            .ToList();

        var history = local.ChallengeHistory.Concat(remote.ChallengeHistory)
            .GroupBy(h => (h.ChallengeId, h.ExerciseId, h.Goal))
            .Select(g => g.OrderBy(h => h.CompletedOn).First())
            .ToList();

        // Newer copy wins for the profile and the challenge in progress.
        // Exception: a brand-new device (no workouts yet) never overrides real history.
        bool localNewer = (local.UpdatedUtc ?? DateTime.MinValue) >= (remote.UpdatedUtc ?? DateTime.MinValue);
        if (local.Sessions.Count == 0 && remote.Sessions.Count > 0) localNewer = false;
        if (remote.Sessions.Count == 0 && local.Sessions.Count > 0) localNewer = true;
        var newer = localNewer ? local : remote;
        var older = localNewer ? remote : local;

        return new SaveData
        {
            Version = Math.Max(local.Version, remote.Version),
            UpdatedUtc = newer.UpdatedUtc ?? older.UpdatedUtc,
            Profile = newer.Profile ?? older.Profile,
            Sessions = sessions,
            Tests = tests,
            Challenge = newer.Profile is not null ? newer.Challenge : older.Challenge,
            ChallengeHistory = history,
            DeletedSessionIds = deleted.ToList(),
            Active = local.Active,
        };
    }
}
