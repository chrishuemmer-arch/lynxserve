using Microsoft.Data.Sqlite;

namespace LynxServe.Services;

public sealed class DatabaseBackupService(IWebHostEnvironment environment, ILogger<DatabaseBackupService> logger)
{
    private static readonly string AppDataPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LynxServe");
    private static readonly string DatabasePath = Path.Combine(AppDataPath, "lynxserve.db");
    private static readonly string BackupDirectory = Path.Combine(AppDataPath, "backups");
    private const string PendingRestoreFile = "lynxserve.db.restore-pending";

    public static string GetDatabasePath() => DatabasePath;

    public void CreateBackup()
    {
        if (!File.Exists(DatabasePath))
        {
            return;
        }

        Directory.CreateDirectory(BackupDirectory);
        var backupPath = Path.Combine(BackupDirectory, $"lynxserve-{DateTime.Now:yyyyMMdd-HHmmss}.db");

        using var source = new SqliteConnection($"Data Source={DatabasePath};Mode=ReadOnly");
        using var destination = new SqliteConnection($"Data Source={backupPath}");
        source.Open();
        destination.Open();
        source.BackupDatabase(destination);

        RemoveOldBackups(BackupDirectory);
        logger.LogInformation("Datenbanksicherung erstellt: {BackupPath}", backupPath);
    }

    /// <summary>Gibt true zurück, wenn heute bereits ein Backup existiert.</summary>
    public bool BackupExistsToday()
    {
        var todayPrefix = $"lynxserve-{DateTime.Now:yyyyMMdd}-";
        return Directory.Exists(BackupDirectory) &&
            Directory.EnumerateFiles(BackupDirectory, $"{todayPrefix}*.db").Any();
    }

    /// <summary>Listet verfügbare Backups (neueste zuerst).</summary>
    public List<BackupInfo> GetBackups()
    {
        var list = new List<BackupInfo>();
        if (!Directory.Exists(BackupDirectory))
        {
            return list;
        }

        foreach (var file in Directory.EnumerateFiles(BackupDirectory, "lynxserve-*.db"))
        {
            var name = Path.GetFileName(file);
            var info = new FileInfo(file);
            list.Add(new BackupInfo(name, info.Length, info.LastWriteTime));
        }

        return list.OrderByDescending(b => b.CreatedAt).ToList();
    }

    /// <summary>
    /// Stellt eine Sicherung wieder her. Da die Datenbank gerade verwendet wird,
    /// wird die Wiederherstellung auf den nächsten App-Start verschoben.
    /// </summary>
    public bool RequestRestore(string backupFileName)
    {
        // Sicherstellen, dass nur Dateinamen aus dem Backup-Ordner akzeptiert werden
        if (string.IsNullOrWhiteSpace(backupFileName) ||
            Path.GetFileName(backupFileName) != backupFileName ||
            !backupFileName.StartsWith("lynxserve-", StringComparison.Ordinal) ||
            !backupFileName.EndsWith(".db", StringComparison.Ordinal))
        {
            return false;
        }

        var backupPath = Path.Combine(BackupDirectory, backupFileName);
        if (!File.Exists(backupPath))
        {
            return false;
        }

        Directory.CreateDirectory(AppDataPath);
        // Aktuelle DB als Sicherheitskopie behalten
        if (File.Exists(DatabasePath))
        {
            var safetyPath = Path.Combine(AppDataPath, $"lynxserve.db.before-restore-{DateTime.Now:yyyyMMdd-HHmmss}");
            File.Copy(DatabasePath, safetyPath, overwrite: true);
        }

        File.Copy(backupPath, Path.Combine(AppDataPath, PendingRestoreFile), overwrite: true);
        logger.LogInformation("Wiederherstellung angefordert: {Backup}", backupFileName);
        return true;
    }

    /// <summary>Wird beim App-Start aufgerufen, bevor die DB geöffnet wird.</summary>
    public void ApplyPendingRestore()
    {
        var pendingPath = Path.Combine(AppDataPath, PendingRestoreFile);
        if (!File.Exists(pendingPath))
        {
            return;
        }

        try
        {
            // WAL/SHM-Dateien der alten DB entfernen
            foreach (var suffix in new[] { "", "-wal", "-shm" })
            {
                var oldFile = DatabasePath + suffix;
                if (File.Exists(oldFile))
                {
                    File.Delete(oldFile);
                }
            }

            File.Move(pendingPath, DatabasePath);
            logger.LogInformation("Datenbank aus Sicherung wiederhergestellt.");
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Wiederherstellung der Datenbank fehlgeschlagen.");
            try { File.Delete(pendingPath); } catch { }
        }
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

public sealed record BackupInfo(string FileName, long SizeBytes, DateTime CreatedAt);
