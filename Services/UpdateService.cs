using System.Net.Http;
using System.Text.Json;

namespace LynxServe.Services;

public class UpdateService
{
    private readonly HttpClient _httpClient;
    private const string UpdateServerUrl = "http://192.168.2.13:8080";
    private const string VersionFile = "version.json";

    public UpdateService()
    {
        _httpClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(10)
        };
    }

    public async Task<UpdateInfo?> CheckForUpdateAsync()
    {
        try
        {
            var versionUrl = $"{UpdateServerUrl}/{VersionFile}";
            var response = await _httpClient.GetAsync(versionUrl);
            
            if (!response.IsSuccessStatusCode)
                return null;

            var content = await response.Content.ReadAsStringAsync();
            var remoteVersion = JsonSerializer.Deserialize<VersionInfo>(content);
            
            if (remoteVersion is null)
                return null;

            var currentVersion = GetCurrentVersion();
            
            if (IsNewerVersion(remoteVersion.Version, currentVersion))
            {
                return new UpdateInfo
                {
                    Version = remoteVersion.Version,
                    DownloadUrl = remoteVersion.DownloadUrl,
                    ReleaseNotes = remoteVersion.ReleaseNotes,
                    IsMandatory = remoteVersion.IsMandatory
                };
            }

            return null;
        }
        catch
        {
            // Server nicht erreichbar - still ignorieren
            return null;
        }
    }

    public async Task<bool> DownloadUpdateAsync(UpdateInfo updateInfo, string downloadPath)
    {
        try
        {
            var response = await _httpClient.GetAsync(updateInfo.DownloadUrl);
            response.EnsureSuccessStatusCode();

            var content = await response.Content.ReadAsByteArrayAsync();
            await File.WriteAllBytesAsync(downloadPath, content);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private string GetCurrentVersion()
    {
        // Version aus Assembly-Informationen lesen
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
}

public class VersionInfo
{
    public string Version { get; set; } = "";
    public string DownloadUrl { get; set; } = "";
    public string? ReleaseNotes { get; set; }
    public bool IsMandatory { get; set; }
}
