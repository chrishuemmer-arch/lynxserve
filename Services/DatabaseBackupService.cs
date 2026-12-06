using Microsoft.Data.Sqlite;

namespace LynxServe.Services;

public sealed class DatabaseBackupService(IWebHostEnvironment environment, ILogger<DatabaseBackupService> logger)
{
    public void CreateBackup()
    {
        var databasePath = Path.Combine(environment.ContentRootPath, "lynxserve.db");
        if (!File.Exists(databasePath))
        {
            return;
        }

        var backupDirectory = Path.Combine(environment.ContentRootPath, "backups");
        Directory.CreateDirectory(backupDirectory);
        var backupPath = Path.Combine(backupDirectory, $"lynxserve-{DateTime.Now:yyyyMMdd-HHmmss}.db");

        using var source = new SqliteConnection($"Data Source={databasePath};Mode=ReadOnly");
        using var destination = new SqliteConnection($"Data Source={backupPath}");
        source.Open();
        destination.Open();
        source.BackupDatabase(destination);

        RemoveOldBackups(backupDirectory);
        logger.LogInformation("Datenbanksicherung erstellt: {BackupPath}", backupPath);
    }

    private static void RemoveOldBackups(string backupDirectory)
    {
        var cutoff = DateTime.Now.AddDays(-30);
        foreach (var file in Directory.EnumerateFiles(backupDirectory, "lynxserve-*.db"))
        {
            if (File.GetLastWriteTime(file) < cutoff)
            {
                File.Delete(file);
            }
        }
    }
}
