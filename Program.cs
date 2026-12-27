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
        Console.WriteLine("Usage: LynxServe.exe --generate-license --hardware-id <HARDWARE_ID> [--expires <YYYY-MM-DD|PERM>]");
        Console.WriteLine("Example: LynxServe.exe --generate-license --hardware-id FA294B7AE94B5050 --expires 2027-12-31");
        Console.WriteLine("         LynxServe.exe --generate-license --hardware-id FA294B7AE94B5050 --perpetual");
        return;
    }

    // Parse expiry: --expires YYYY-MM-DD or --perpetual (default: 1 year)
    string expiryPart = "PERM";
    var expiresIndex = Array.IndexOf(args, "--expires");
    if (expiresIndex >= 0 && expiresIndex + 1 < args.Length)
    {
        var expiresInput = args[expiresIndex + 1];
        if (DateTime.TryParse(expiresInput, out var expiryDate))
        {
            expiryPart = expiryDate.ToString("yyyyMMdd");
        }
        else
        {
            Console.WriteLine($"Ungültiges Ablaufdatum: {expiresInput} (Format: YYYY-MM-DD)");
            return;
        }
    }
    else if (!args.Contains("--perpetual"))
    {
        // Default: 1 year from now
        expiryPart = DateTime.Now.AddYears(1).ToString("yyyyMMdd");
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
    var licenseKey = LicenseService.GenerateLicenseKey(hardwareId, privateKeyPem, expiryPart);

    var expiryDisplay = expiryPart == "PERM" ? "unbefristet" : $"bis {expiryPart.Substring(6, 2)}.{expiryPart.Substring(4, 2)}.{expiryPart.Substring(0, 4)}";
    Console.WriteLine($"Generierter Lizenzschlüssel für Hardware-ID {hardwareId} ({expiryDisplay}):");
    Console.WriteLine($"{licenseKey}");
    Console.WriteLine("\nSende diesen Schlüssel an den Kunden.");
    return;
}

// Revoke a license key (developer only - adds key to revocation list)
if (args.Contains("--revoke-license"))
{
    var keyIndex = Array.IndexOf(args, "--key");
    string? licenseKey = null;

    if (keyIndex >= 0 && keyIndex + 1 < args.Length)
    {
        licenseKey = args[keyIndex + 1];
    }
    else
    {
        Console.WriteLine("Usage: LynxServe.exe --revoke-license --key <LIZENZSCHLUESSEL>");
        Console.WriteLine("Example: LynxServe.exe --revoke-license --key LXS-...");
        return;
    }

    if (string.IsNullOrWhiteSpace(licenseKey) || !licenseKey.Trim().StartsWith("LXS-"))
    {
        Console.WriteLine("Ungültiger Lizenzschlüssel (muss mit 'LXS-' beginnen).");
        return;
    }

    licenseKey = licenseKey.Trim();

    // Find project root (walk up from base directory looking for .csproj)
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    string? projectRoot = null;
    while (dir is not null)
    {
        if (Directory.EnumerateFiles(dir.FullName, "*.csproj").Any())
        {
            projectRoot = dir.FullName;
            break;
        }
        dir = dir.Parent;
    }

    var revokePath = projectRoot is not null
        ? Path.Combine(projectRoot, "revoked-licenses.txt")
        : Path.Combine(AppContext.BaseDirectory, "revoked-licenses.txt");

    // Avoid duplicates
    var existing = File.Exists(revokePath) ? File.ReadAllLines(revokePath) : [];
    if (existing.Any(line => line.Trim().Equals(licenseKey, StringComparison.OrdinalIgnoreCase)))
    {
        Console.WriteLine("Dieser Lizenzschlüssel ist bereits widerrufen.");
        return;
    }

    File.AppendAllText(revokePath, licenseKey + Environment.NewLine);
    Console.WriteLine($"Lizenz widerrufen: {licenseKey}");
    Console.WriteLine($"Eingetragen in: {revokePath}");
    Console.WriteLine("\nWICHTIG: Baue eine neue Version und erstelle einen GitHub Release,");
    Console.WriteLine("damit der Auto-Updater die Sperre an alle Kunden verteilt.");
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
builder.Services.AddSingleton<UpdateCheckService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<UpdateCheckService>());

var configuredPort = TryReadConfiguredPort(databasePath) ?? 5710;
if (configuredPort is > 0 and < 65536)
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{configuredPort}");
}

var app = builder.Build();

// Ausstehende Datenbank-Wiederherstellung (aus Einstellungen) vor DB-Zugriff anwenden
app.Services.GetRequiredService<DatabaseBackupService>().ApplyPendingRestore();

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
        Console.WriteLine("Keine gültige Lizenz gefunden.");
        Console.WriteLine($"Lizenz aktivieren: http://localhost:{configuredPort}/license");
        Console.WriteLine("Oder per Konsole: LynxServe.exe --license <LIZENZSCHLUESSEL>");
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

// Tägliches Backup – nur wenn für heute noch keines existiert (verhindert Backup-Flut bei Neustarts)
var backupService = app.Services.GetRequiredService<DatabaseBackupService>();
if (!backupService.BackupExistsToday())
{
    backupService.CreateBackup();
}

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

// License activation page (always reachable, even without valid license)
app.MapGet("/license", (LicenseService licenseService, HardwareIdService hardwareIdService) =>
{
    if (licenseService.IsLicensed)
    {
        return Results.Redirect("/");
    }

    var hardwareId = hardwareIdService.GetHardwareId();
    var html = $$"""
<!DOCTYPE html>
<html lang="de">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>LynxServe – Lizenz aktivieren</title>
<style>
  * { box-sizing: border-box; }
  body { font-family: 'Segoe UI', system-ui, sans-serif; background: #f4f3f0; display: flex; align-items: center; justify-content: center; min-height: 100vh; margin: 0; }
  .card { background: #fff; border-radius: 12px; box-shadow: 0 4px 24px rgba(0,0,0,.08); padding: 32px; max-width: 480px; width: 90%; }
  h1 { font-size: 22px; margin: 0 0 4px; }
  .sub { color: #666; font-size: 14px; margin-bottom: 20px; }
  .hw { background: #f8f8f6; border: 1px solid #e0ded8; border-radius: 8px; padding: 12px; font-family: Consolas, monospace; font-size: 18px; text-align: center; letter-spacing: 1px; margin-bottom: 8px; user-select: all; }
  label { display: block; font-size: 13px; font-weight: 600; margin: 16px 0 6px; }
  input { width: 100%; padding: 10px 12px; border: 1px solid #ccc; border-radius: 8px; font-size: 15px; font-family: Consolas, monospace; }
  button { width: 100%; margin-top: 20px; padding: 12px; background: #0d6efd; color: #fff; border: none; border-radius: 8px; font-size: 15px; font-weight: 600; cursor: pointer; }
  button:hover { background: #0b5ed7; }
  .error { color: #dc3545; font-size: 13px; margin-top: 12px; min-height: 18px; }
  .steps { font-size: 13px; color: #555; line-height: 1.6; margin-top: 20px; padding-top: 16px; border-top: 1px solid #eee; }
  .steps b { color: #333; }
</style>
</head>
<body>
<div class="card">
  <h1>LynxServe</h1>
  <div class="sub">Bitte gib deinen Lizenzschlüssel ein, um die App zu aktivieren.</div>

  <label for="hw">Hardware-ID (an den Entwickler senden):</label>
  <div class="hw" id="hw">{{hardwareId}}</div>

  <label for="key">Lizenzschlüssel:</label>
  <input id="key" type="text" placeholder="LXS-..." autocomplete="off" spellcheck="false">

  <button onclick="activate()">Aktivieren</button>
  <div class="error" id="error"></div>

  <div class="steps">
    <b>So geht's:</b><br>
    1. Sende die Hardware-ID oben an den Entwickler.<br>
    2. Du erhältst einen Lizenzschlüssel.<br>
    3. Gib ihn hier ein und klicke auf "Aktivieren".
  </div>
</div>
<script>
async function activate() {
    const key = document.getElementById('key').value.trim();
    const err = document.getElementById('error');
    err.textContent = '';
    if (!key) { err.textContent = 'Bitte Lizenzschlüssel eingeben.'; return; }
    try {
        const res = await fetch('/license/activate', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ key: key })
        });
        const data = await res.json();
        if (data.success) {
            window.location.href = '/';
        } else {
            err.textContent = data.error || 'Aktivierung fehlgeschlagen.';
        }
    } catch (e) {
        err.textContent = 'Verbindungsfehler. Bitte erneut versuchen.';
    }
}
document.getElementById('key').addEventListener('keydown', function(e) {
    if (e.key === 'Enter') activate();
});
</script>
</body>
</html>
""";
    return Results.Content(html, "text/html; charset=utf-8");
});

// Update installieren: startet den heruntergeladenen Installer (beendet die App selbst)
app.MapPost("/update/install", (UpdateCheckService updateCheck) =>
{
    var info = updateCheck.AvailableUpdate;
    if (info?.DownloadPath is null || !File.Exists(info.DownloadPath))
    {
        return Results.NotFound(new { success = false, error = "Kein Update vorhanden oder noch nicht heruntergeladen." });
    }
    try
    {
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = info.DownloadPath,
            UseShellExecute = true
        });
        return Results.Ok(new { success = true });
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { success = false, error = ex.Message });
    }
});

app.MapPost("/license/activate", async (HttpContext context, LicenseService licenseService, HardwareIdService hardwareIdService) =>
{
    var hardwareId = hardwareIdService.GetHardwareId();
    string? key = null;
    try
    {
        using var reader = new StreamReader(context.Request.Body);
        var body = await reader.ReadToEndAsync();
        using var doc = System.Text.Json.JsonDocument.Parse(body);
        if (doc.RootElement.TryGetProperty("key", out var k))
        {
            key = k.GetString();
        }
    }
    catch { }

    if (!string.IsNullOrWhiteSpace(key) && licenseService.ValidateOrRegister(key.Trim(), hardwareId))
    {
        return Results.Json(new { success = true });
    }
    return Results.Json(new { success = false, error = "Ungültiger Lizenzschlüssel oder Hardware-ID stimmt nicht überein." }, statusCode: 400);
});

// License gate: redirect all requests to /license when not licensed
app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value ?? string.Empty;
    if (path.StartsWith("/license", StringComparison.OrdinalIgnoreCase))
    {
        await next();
        return;
    }

    var licenseService = context.RequestServices.GetRequiredService<LicenseService>();
    if (!licenseService.IsLicensed)
    {
        context.Response.Redirect("/license");
        return;
    }

    await next();
});

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

// Open browser automatically on startup
var appUrl = $"http://localhost:{configuredPort}";
_ = Task.Run(async () =>
{
    await Task.Delay(1200);
    try
    {
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(appUrl) { UseShellExecute = true });
    }
    catch { }
});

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
