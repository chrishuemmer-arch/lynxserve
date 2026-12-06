namespace LynxServe.Services;

/// <summary>
/// Erstellt einmal pro Tag eine Datenbanksicherung, solange die Anwendung läuft.
/// Der Start-Backup in <see cref="Program"/> deckt den ersten Tag ab;
/// hier wird nur nachgeholt, wenn noch kein Backup für das aktuelle Datum existiert.
/// </summary>
public sealed class DailyBackupService(
    DatabaseBackupService backupService,
    IWebHostEnvironment environment,
    ILogger<DailyBackupService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                var backupDirectory = Path.Combine(environment.ContentRootPath, "backups");
                var todayPrefix = $"lynxserve-{DateTime.Now:yyyyMMdd}-";
                var backupExistsToday = Directory.Exists(backupDirectory) &&
                    Directory.EnumerateFiles(backupDirectory, $"{todayPrefix}*.db").Any();

                if (!backupExistsToday)
                {
                    backupService.CreateBackup();
                    logger.LogInformation("Tägliche Datenbanksicherung erstellt.");
                }
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Tägliche Datenbanksicherung fehlgeschlagen.");
            }
        }
    }
}
