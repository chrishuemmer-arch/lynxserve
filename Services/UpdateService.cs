using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LynxServe.Services;

public class UpdateService
{
    private readonly HttpClient _httpClient;
    private const string GitHubRepo = "chrishuemmer-arch/lynxserve";
    private const string ApiUrl = $"https://api.github.com/repos/{GitHubRepo}/releases/latest";

    /// <summary>Letzter Fehler beim Update-Check (für Diagnose in der UI).</summary>
    public string? LastError { get; private set; }

    public UpdateService()
    {
        _httpClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(15)
        };
        _httpClient.DefaultRequestHeaders.Add("User-Agent", "LynxServe-App");
    }

    public async Task<UpdateInfo?> CheckForUpdateAsync()
    {
        LastError = null;
        try
        {
            var response = await _httpClient.GetAsync(ApiUrl);

            if (!response.IsSuccessStatusCode)
            {
                LastError = $"GitHub antwortet mit HTTP {(int)response.StatusCode}";
                return null;
            }

            var content = await response.Content.ReadAsStringAsync();
            var release = JsonSerializer.Deserialize<GitHubRelease>(content);

            if (release is null || release.Assets.Count == 0)
            {
                LastError = "Keine Release-Assets gefunden";
                return null;
            }

            // Find the setup exe
            var setupAsset = release.Assets.FirstOrDefault(a =>
                a.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));

            if (setupAsset is null)
            {
                LastError = "Kein Setup-EXE im Release";
                return null;
            }

            var currentVersion = GetCurrentVersion();
            var latestVersion = release.TagName.TrimStart('v');

            if (IsNewerVersion(latestVersion, currentVersion))
            {
                return new UpdateInfo
                {
                    Version = latestVersion,
                    DownloadUrl = setupAsset.BrowserDownloadUrl,
                    ReleaseNotes = release.Body,
                    IsMandatory = false
                };
            }

            return null;
        }
        catch (Exception ex)
        {
            // GitHub nicht erreichbar - Fehler für Diagnose speichern
            LastError = $"{ex.GetType().Name}: {ex.Message}";
            return null;
        }
    }

    public async Task<bool> DownloadUpdateAsync(UpdateInfo updateInfo, string downloadPath)
    {
        try
        {
            var response = await _httpClient.GetAsync(updateInfo.DownloadUrl);
            if (!response.IsSuccessStatusCode)
            {
                LastError = $"Download fehlgeschlagen: HTTP {(int)response.StatusCode}";
                return false;
            }

            var content = await response.Content.ReadAsByteArrayAsync();
            await File.WriteAllBytesAsync(downloadPath, content);
            return true;
        }
        catch (Exception ex)
        {
            LastError = $"Download-Fehler: {ex.GetType().Name}: {ex.Message}";
            return false;
        }
    }

    private string GetCurrentVersion()
    {
        var assembly = System.Reflection.Assembly.GetExecutingAssembly();
        var version = assembly.GetName().Version?.ToString() ?? "1.0.0";
        return version;
    }

    private bool IsNewerVersion(string remote, string current)
    {
        try
        {
            var remoteParts = remote.Split('.').Select(int.Parse).ToArray();
            var currentParts = current.Split('.').Select(int.Parse).ToArray();

            for (int i = 0; i < Math.Max(remoteParts.Length, currentParts.Length); i++)
            {
                var r = i < remoteParts.Length ? remoteParts[i] : 0;
                var c = i < currentParts.Length ? currentParts[i] : 0;

                if (r > c) return true;
                if (r < c) return false;
            }

            return false;
        }
        catch
        {
            return false;
        }
    }
}

public class UpdateInfo
{
    public string Version { get; set; } = "";
    public string DownloadUrl { get; set; } = "";
    public string? ReleaseNotes { get; set; }
    public bool IsMandatory { get; set; }
    public string? DownloadPath { get; set; }
}

public class GitHubRelease
{
    [JsonPropertyName("tag_name")]
    public string TagName { get; set; } = "";
    [JsonPropertyName("body")]
    public string? Body { get; set; }
    [JsonPropertyName("assets")]
    public List<GitHubAsset> Assets { get; set; } = new();
}

public class GitHubAsset
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = "";
    [JsonPropertyName("browser_download_url")]
    public string BrowserDownloadUrl { get; set; } = "";
    [JsonPropertyName("size")]
    public long Size { get; set; }
}
