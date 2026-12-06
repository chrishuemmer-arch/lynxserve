using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace LynxServe.Data;

/// <summary>
/// Einmalige Schema-Nachrüstung für Datenbanken, die vor der Einführung von
/// EF-Core-Migrationen per <c>EnsureCreated</c> und manueller DDL angelegt wurden.
/// Alle Anweisungen sind idempotent und werden nur ausgeführt, wenn die Datenbank
/// Tabellen, aber keinen Migrations-Verlauf enthält.
/// </summary>
public static class LegacyDatabaseInitializer
{
    public static void Apply(OrderDbContext db)
    {
        db.Database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS Products (Id INTEGER NOT NULL CONSTRAINT PK_Products PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL, Price TEXT NOT NULL, Category INTEGER NOT NULL)");
        try
        {
            db.Database.ExecuteSqlRaw("ALTER TABLE Orders ADD COLUMN Category INTEGER NOT NULL DEFAULT 0");
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode == 1 && exception.Message.Contains("duplicate column name", StringComparison.OrdinalIgnoreCase))
        {
            // Die Spalte existiert bereits in einer zuvor aktualisierten Datenbank.
        }
        try
        {
            db.Database.ExecuteSqlRaw("ALTER TABLE Products ADD COLUMN StockQuantity INTEGER NULL");
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode == 1 && exception.Message.Contains("duplicate column name", StringComparison.OrdinalIgnoreCase))
        {
            // Die Spalte existiert bereits in einer zuvor aktualisierten Datenbank.
        }
        try
        {
            db.Database.ExecuteSqlRaw(
                "ALTER TABLE Orders ADD COLUMN ProductId INTEGER NULL");
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode == 1 && exception.Message.Contains("duplicate column name", StringComparison.OrdinalIgnoreCase))
        {
            // Die Spalte existiert bereits.
        }
        try
        {
            db.Database.ExecuteSqlRaw(
                "ALTER TABLE Orders ADD COLUMN CompletedAt TEXT NULL");
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode == 1 && exception.Message.Contains("duplicate column name", StringComparison.OrdinalIgnoreCase))
        {
            // Die Spalte existiert bereits.
        }
        try
        {
            db.Database.ExecuteSqlRaw(
                "ALTER TABLE Orders ADD COLUMN CancelledAt TEXT NULL");
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode == 1 && exception.Message.Contains("duplicate column name", StringComparison.OrdinalIgnoreCase))
        {
            // Die Spalte existiert bereits.
        }
        try
        {
            db.Database.ExecuteSqlRaw(
                "ALTER TABLE Orders ADD COLUMN CancellationReason TEXT NULL");
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode == 1 && exception.Message.Contains("duplicate column name", StringComparison.OrdinalIgnoreCase))
        {
            // Die Spalte existiert bereits.
        }

        try
        {
            db.Database.ExecuteSqlRaw(
                "ALTER TABLE Orders ADD COLUMN StockReserved INTEGER NOT NULL DEFAULT 0");
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode == 1 && exception.Message.Contains("duplicate column name", StringComparison.OrdinalIgnoreCase))
        {
            // Die Spalte existiert bereits.
        }

        try
        {
            db.Database.ExecuteSqlRaw(
                "ALTER TABLE Orders ADD COLUMN Paid INTEGER NOT NULL DEFAULT 0");
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode == 1 && exception.Message.Contains("duplicate column name", StringComparison.OrdinalIgnoreCase))
        {
            // Die Spalte existiert bereits.
        }
        try
        {
            db.Database.ExecuteSqlRaw("ALTER TABLE Products ADD COLUMN SortOrder INTEGER NOT NULL DEFAULT 0");
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode == 1 && exception.Message.Contains("duplicate column name", StringComparison.OrdinalIgnoreCase))
        {
            // Die Spalte existiert bereits in einer zuvor aktualisierten Datenbank.
        }
        try
        {
            db.Database.ExecuteSqlRaw("ALTER TABLE Orders ADD COLUMN UnitPrice TEXT NOT NULL DEFAULT 0");
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode == 1 && exception.Message.Contains("duplicate column name", StringComparison.OrdinalIgnoreCase))
        {
            // Die Spalte existiert bereits in einer zuvor aktualisierten Datenbank.
        }
        db.Database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS TablePayments (Id INTEGER NOT NULL CONSTRAINT PK_TablePayments PRIMARY KEY AUTOINCREMENT, TableNumber INTEGER NOT NULL, AmountPaid TEXT NOT NULL, PaymentRequested INTEGER NOT NULL, UpdatedAt TEXT NOT NULL)");
        db.Database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS JournalEntries (Id INTEGER NOT NULL CONSTRAINT PK_JournalEntries PRIMARY KEY AUTOINCREMENT, CreatedAt TEXT NOT NULL, TableNumber INTEGER NOT NULL, Type INTEGER NOT NULL, Amount TEXT NOT NULL)");
        db.Database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS ZReports (Id INTEGER NOT NULL CONSTRAINT PK_ZReports PRIMARY KEY AUTOINCREMENT, Number INTEGER NOT NULL, ClosedAt TEXT NOT NULL, Total TEXT NOT NULL, TipTotal TEXT NOT NULL DEFAULT 0, PaymentCount INTEGER NOT NULL, CancellationTotal TEXT NOT NULL)");
        try
        {
            db.Database.ExecuteSqlRaw("ALTER TABLE ZReports ADD COLUMN TipTotal TEXT NOT NULL DEFAULT 0");
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode == 1 && exception.Message.Contains("duplicate column name", StringComparison.OrdinalIgnoreCase))
        {
            // Die Spalte existiert bereits.
        }
        db.Database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS AdminSettings (Id INTEGER NOT NULL CONSTRAINT PK_AdminSettings PRIMARY KEY, AdminPinHash TEXT NOT NULL)");
        db.Database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS ProductOptionGroups (Id INTEGER NOT NULL CONSTRAINT PK_ProductOptionGroups PRIMARY KEY AUTOINCREMENT, ProductId INTEGER NOT NULL, Name TEXT NOT NULL, Required INTEGER NOT NULL, MultipleSelection INTEGER NOT NULL DEFAULT 0)");
        try
        {
            db.Database.ExecuteSqlRaw("ALTER TABLE ProductOptionGroups ADD COLUMN MultipleSelection INTEGER NOT NULL DEFAULT 0");
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode == 1 && exception.Message.Contains("duplicate column name", StringComparison.OrdinalIgnoreCase))
        {
            // Bestehende Gruppen bleiben standardmäßig Einzelauswahl.
        }
        db.Database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS ProductOptions (Id INTEGER NOT NULL CONSTRAINT PK_ProductOptions PRIMARY KEY AUTOINCREMENT, ProductOptionGroupId INTEGER NOT NULL, Name TEXT NOT NULL, PriceAdjustment TEXT NOT NULL)");
        db.Database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS ProductOptionGroupAssignments (Id INTEGER NOT NULL CONSTRAINT PK_ProductOptionGroupAssignments PRIMARY KEY AUTOINCREMENT, ProductId INTEGER NOT NULL, ProductOptionGroupId INTEGER NOT NULL)");
        var assignmentRequiredAdded = false;
        try
        {
            db.Database.ExecuteSqlRaw("ALTER TABLE ProductOptionGroupAssignments ADD COLUMN Required INTEGER NOT NULL DEFAULT 0");
            assignmentRequiredAdded = true;
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode == 1 && exception.Message.Contains("duplicate column name", StringComparison.OrdinalIgnoreCase))
        {
            // Die Spalte existiert bereits.
        }
        if (assignmentRequiredAdded)
        {
            db.Database.ExecuteSqlRaw("UPDATE ProductOptionGroupAssignments SET Required = COALESCE((SELECT Required FROM ProductOptionGroups WHERE ProductOptionGroups.Id = ProductOptionGroupAssignments.ProductOptionGroupId), 0)");
        }
        db.Database.ExecuteSqlRaw("INSERT INTO ProductOptionGroupAssignments (ProductId, ProductOptionGroupId, Required) SELECT ProductId, Id, Required FROM ProductOptionGroups WHERE ProductId <> 0 AND NOT EXISTS (SELECT 1 FROM ProductOptionGroupAssignments WHERE ProductId = ProductOptionGroups.ProductId AND ProductOptionGroupId = ProductOptionGroups.Id)");
        db.Database.ExecuteSqlRaw("UPDATE ProductOptionGroups SET ProductId = 0 WHERE ProductId <> 0");
        try
        {
            db.Database.ExecuteSqlRaw("ALTER TABLE Products ADD COLUMN ButtonColor TEXT NULL");
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode == 1 && exception.Message.Contains("duplicate column name", StringComparison.OrdinalIgnoreCase))
        {
            // Die Spalte existiert bereits in einer zuvor aktualisierten Datenbank.
        }
        try
        {
            db.Database.ExecuteSqlRaw(
                "ALTER TABLE Orders ADD COLUMN OptionsText TEXT NULL");
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode == 1 && exception.Message.Contains("duplicate column name", StringComparison.OrdinalIgnoreCase))
        {
            // Die Spalte existiert bereits.
        }

        try
        {
            db.Database.ExecuteSqlRaw(
                "ALTER TABLE Orders ADD COLUMN Note TEXT NULL");
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode == 1 && exception.Message.Contains("duplicate column name", StringComparison.OrdinalIgnoreCase))
        {
            // Die Spalte existiert bereits.
        }
    }
}
