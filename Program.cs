using LynxServe.Components;
using LynxServe.Data;
using LynxServe.Models;
using LynxServe.Services;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;

// Generate RSA key pair (one-time setup for developer)
if (args.Contains("--generate-keys"))
{
    using var rsa = RSA.Create(2048);
    var privateKey = rsa.ExportRSAPrivateKeyPem();
    var publicKey = rsa.ExportRSAPublicKeyPem();

    var keyDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LynxServe");
    Directory.CreateDirectory(keyDir);

    var privateKeyPath = Path.Combine(keyDir, "license-private-key.pem");
    var publicKeyPath = Path.Combine(keyDir, "license-public-key.pem");

    File.WriteAllText(privateKeyPath, privateKey);
    File.WriteAllText(publicKeyPath, publicKey);

    Console.WriteLine("RSA key pair generated successfully!");
    Console.WriteLine($"Private key saved to: {privateKeyPath}");
    Console.WriteLine($"Public key saved to: {publicKeyPath}");
    Console.WriteLine("\nIMPORTANT: Keep the private key safe! Do not share it.");
    Console.WriteLine("The public key needs to be embedded in the app.");
    return;
}

// Show hardware ID (for license request)
if (args.Contains("--show-hardware-id"))
{
    var hardwareIdService = new HardwareIdService();
    var hardwareId = hardwareIdService.GetHardwareId();
    Console.WriteLine($"Hardware-ID: {hardwareId}");
    Console.WriteLine("Sende diese ID an den Entwickler, um einen Lizenzschlüssel zu erhalten.");
    return;
}

// Handle license key entry via command line
if (args.Contains("--license"))
{
    var licenseIndex = Array.IndexOf(args, "--license");
    string? licenseKey = null;

    if (licenseIndex >= 0 && licenseIndex + 1 < args.Length)
    {
        licenseKey = args[licenseIndex + 1];
    }
    else
    {
        Console.WriteLine("Enter license key (format: LXS-...):");
        licenseKey = Console.ReadLine()?.Trim();
    }

    if (string.IsNullOrEmpty(licenseKey))
    {
        Console.WriteLine("No license key provided.");
        return;
    }

    // Get hardware ID
    var hardwareIdService = new HardwareIdService();
    var licenseService = new LicenseService();
    var hardwareId = hardwareIdService.GetHardwareId();

    // Validate and store license
    if (licenseService.ValidateOrRegister(licenseKey, hardwareId))
    {
        Console.WriteLine($"Lizenz erfolgreich aktiviert!");
        Console.WriteLine($"Hardware-ID: {hardwareId}");
        Console.WriteLine("Du kannst LynxServe jetzt normal starten.");
    }
    else
    {
        Console.WriteLine("Ungültiger Lizenzschlüssel oder Hardware-ID stimmt nicht überein.");
    }
    return;
}

// Generate license key (developer only - requires private key)
if (args.Contains("--generate-license"))
{
    var hardwareIndex = Array.IndexOf(args, "--hardware-id");
    string? hardwareId = null;

    if (hardwareIndex >= 0 && hardwareIndex + 1 < args.Length)
    {
        hardwareId = args[hardwareIndex + 1];
    }
    else
    {
        Console.WriteLine("Usage: LynxServe.exe --generate-license --hardware-id <HARDWARE_ID>");
        Console.WriteLine("Example: LynxServe.exe --generate-license --hardware-id FA294B7AE94B5050");
        return;
    }

    // Load private key
    var keyDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LynxServe");
    var privateKeyPath = Path.Combine(keyDir, "license-private-key.pem");

    if (!File.Exists(privateKeyPath))
    {
        Console.WriteLine("Private key not found. Run '--generate-keys' first.");
        return;
    }

    var privateKeyPem = File.ReadAllText(privateKeyPath);
    var licenseKey = LicenseService.GenerateLicenseKey(hardwareId, privateKeyPem);

    Console.WriteLine($"Generierter Lizenzschlüssel für Hardware-ID {hardwareId}:");
    Console.WriteLine($"{licenseKey}");
    Console.WriteLine("\nSende diesen Schlüssel an den Kunden.");
    return;
}

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Store database in user-writable location (not Program Files)
var appDataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LynxServe");
Directory.CreateDirectory(appDataPath);
var databasePath = Path.Combine(appDataPath, "lynxserve.db");

builder.Services.AddDbContextFactory<OrderDbContext>(options =>
    options.UseSqlite($"Data Source={databasePath}"));
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<ProductService>();
builder.Services.AddScoped<JournalService>();
builder.Services.AddScoped<StatisticsService>();
builder.Services.AddScoped<AppSettingsService>();
builder.Services.AddSingleton<PrinterService>();
builder.Services.AddScoped<AdminPinService>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<UserAccessService>();
builder.Services.AddSingleton<AdminSessionRegistry>();
builder.Services.AddScoped<AdminAccessService>();
builder.Services.AddSingleton<DatabaseBackupService>();
builder.Services.AddHostedService<DailyBackupService>();
builder.Services.AddSingleton<TableStatusNotifier>();
builder.Services.AddSingleton<ProductCatalogNotifier>();
builder.Services.AddScoped<ToastService>();
builder.Services.AddSingleton<HardwareIdService>();
builder.Services.AddSingleton<LicenseService>();
builder.Services.AddSingleton<UpdateService>();

var configuredPort = TryReadConfiguredPort(databasePath) ?? 5710;
if (configuredPort is > 0 and < 65536)
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{configuredPort}");
}

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<OrderDbContext>>();
    using var db = dbFactory.CreateDbContext();

    var appliedMigrations = db.Database.GetAppliedMigrations().ToList();
    // Check if this is a legacy database (has tables but no migrations)
    // Only run LegacyDatabaseInitializer if Orders table exists (created by EnsureCreated)
    var hasOrdersTable = db.Database
        .SqlQuery<long>($"SELECT COUNT(*) AS \"Value\" FROM sqlite_master WHERE type = 'table' AND name = 'Orders'")
        .First() > 0;

    if (appliedMigrations.Count == 0 && hasOrdersTable)
    {
        // Altbestand: Datenbank wurde vor der Migration-Umstellung per Hand angelegt.
        // Schema nachrüsten und den Initialzustand als Baseline markieren.
        LegacyDatabaseInitializer.Apply(db);
        var migrationId = db.Database.GetMigrations().First();
        var productVersion = typeof(DbContext).Assembly.GetName().Version?.ToString(3) ?? string.Empty;
        db.Database.ExecuteSqlRaw(
            "CREATE TABLE IF NOT EXISTS \"__EFMigrationsHistory\" (\"MigrationId\" TEXT NOT NULL CONSTRAINT \"PK___EFMigrationsHistory\" PRIMARY KEY, \"ProductVersion\" TEXT NOT NULL)");
        db.Database.ExecuteSqlRaw(
            "INSERT INTO \"__EFMigrationsHistory\" (\"MigrationId\", \"ProductVersion\") VALUES ({0}, {1})",
            migrationId, productVersion);
    }

    db.Database.Migrate();
    db.Database.ExecuteSqlRaw(
        "UPDATE Orders SET CompletedAt = CreatedAt WHERE Status = 2 AND CompletedAt IS NULL");

    // License Check
    var hardwareIdService = scope.ServiceProvider.GetRequiredService<HardwareIdService>();
    var licenseService = scope.ServiceProvider.GetRequiredService<LicenseService>();
    var currentHardwareId = hardwareIdService.GetHardwareId();

    // Check if license exists
    if (!licenseService.CheckExistingLicense(currentHardwareId))
    {
        Console.WriteLine("╔══════════════════════════════════════════════════════════════╗");
        Console.WriteLine("║ LYNXSERVE LIZENZ ERFORDERLICH                                ║");
        Console.WriteLine("╚══════════════════════════════════════════════════════════════╝");
        Console.WriteLine();
        Console.WriteLine($"Hardware-ID: {currentHardwareId}");
        Console.WriteLine();
        Console.WriteLine("So aktivierst du LynxServe:");
        Console.WriteLine("1. Sende diese Hardware-ID an den Entwickler");
        Console.WriteLine("2. Erhalte einen Lizenzschlüssel");
        Console.WriteLine("3. Führe aus: LynxServe.exe --license <DEIN_LIZENZSCHLUESSEL>");
        Console.WriteLine();
        Console.WriteLine("Oder führe aus: LynxServe.exe --show-hardware-id");
        Console.WriteLine();
        Console.WriteLine("Beliebige Taste zum Beenden...");
        Console.ReadKey();
        Environment.Exit(1);
    }

    if (!db.Products.Any())
    {
        db.Products.AddRange(
            new Product { Name = "Bier", Price = 3.50m, Category = ProductCategory.Getraenk },
            new Product { Name = "Weizen", Price = 4.00m, Category = ProductCategory.Getraenk },
            new Product { Name = "Cola", Price = 2.50m, Category = ProductCategory.Getraenk },
            new Product { Name = "Currywurst", Price = 8.50m, Category = ProductCategory.Speise },
            new Product { Name = "Schnitzel", Price = 12.00m, Category = ProductCategory.Speise });
        db.SaveChanges();
    }

    var schnitzel = db.Products.AsEnumerable()
        .FirstOrDefault(product => product.Name.StartsWith("Schnitzel", StringComparison.Ordinal));
    var hasBeilage = schnitzel is not null && db.ProductOptionGroupAssignments.Any(assignment =>
        assignment.ProductId == schnitzel.Id &&
        db.ProductOptionGroups.Any(group => group.Id == assignment.ProductOptionGroupId && group.Name == "Beilage"));
    if (schnitzel is not null && !hasBeilage)
    {
        var group = new ProductOptionGroup
        {
            ProductId = 0,
            Name = "Beilage",
            Required = true,
            Options =
            [
                new ProductOption { Name = "Spätzle" },
                new ProductOption { Name = "Pommes" },
                new ProductOption { Name = "Bratkartoffeln", PriceAdjustment = 1.00m }
            ]
        };
        db.ProductOptionGroups.Add(group);
        db.SaveChanges();
        db.ProductOptionGroupAssignments.Add(new ProductOptionGroupAssignment
        {
            ProductId = schnitzel.Id,
            ProductOptionGroupId = group.Id,
            Required = true
        });
        db.SaveChanges();
    }
}

app.Services.GetRequiredService<DatabaseBackupService>().CreateBackup();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
if (!app.Configuration.GetValue<bool>("DisableHttpsRedirection"))
{
    app.UseHttpsRedirection();
}

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

static int? TryReadConfiguredPort(string dbPath)
{
    try
    {
        if (!File.Exists(dbPath))
        {
            return null;
        }

        using var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={dbPath};Mode=ReadOnly");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT \"Port\" FROM \"AdminSettings\" WHERE \"Id\" = 1";
        var value = command.ExecuteScalar();
        return value is long portLong ? (int)portLong : value is int portInt ? portInt : null;
    }
    catch
    {
        return null;
    }
}
