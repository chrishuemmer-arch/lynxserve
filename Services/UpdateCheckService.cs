using LynxServe.Services;

namespace LynxServe.Services;

/// <summary>
/// Prüft im Hintergrund (auch ohne geöffneten Browser) regelmässig auf Updates
/// und lädt verfügbare Versionen automatisch herunter.
/// </summary>
public class UpdateCheckService : BackgroundService
{
    private readonly UpdateService _updateService;
    private readonly ILogger<UpdateCheckService> _logger;

    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(15);

    public UpdateInfo? AvailableUpdate { get; private set; }
    public bool IsChecking { get; private set; }
    public DateTime? LastCheck { get; private set; }
    public string? LastError => _updateService.LastError;
    public event Action? UpdateAvailableChanged;

    public UpdateCheckService(UpdateService updateService, ILogger<UpdateCheckService> logger)
    {
        _updateService = updateService;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(InitialDelay, stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                await CheckAsync(stoppingToken);
                await Task.Delay(CheckInterval, stoppingToken);
            }
        }
        catch (OperationCanceledException) { }
    }

    public async Task CheckAsync(CancellationToken cancellationToken = default)
    {
        if (IsChecking)
        {
            return;
        }
        IsChecking = true;
        try
        {
            var info = await _updateService.CheckForUpdateAsync();
            if (info is not null && AvailableUpdate?.Version != info.Version)
            {
                // Auto-Download in den Update-Ordner
                var updateDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "LynxServe", "updates");
                Directory.CreateDirectory(updateDir);
                var downloadPath = Path.Combine(updateDir, $"LynxServe-Setup-{info.Version}.exe");

                if (!File.Exists(downloadPath))
                {
                    _logger.LogInformation("Update {Version} wird heruntergeladen ...", info.Version);
                    var downloaded = await _updateService.DownloadUpdateAsync(info, downloadPath);
                    if (!downloaded)
                    {
                        _logger.LogWarning("Update-Download fehlgeschlagen");
                        IsChecking = false;
                        LastCheck = DateTime.Now;
                        return;
                    }
                }

                info.DownloadPath = downloadPath;
                AvailableUpdate = info;
                _logger.LogInformation("Update verfügbar: {Version}", info.Version);
                UpdateAvailableChanged?.Invoke();
            }
            else if (info is null)
            {
                AvailableUpdate = null;
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug("Update-Check fehlgeschlagen: {Message}", ex.Message);
        }
        finally
        {
            IsChecking = false;
            LastCheck = DateTime.Now;
        }
    }
}
