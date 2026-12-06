using LynxServe.Components;
using LynxServe.Data;
using LynxServe.Models;
using LynxServe.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
var databasePath = Path.Combine(builder.Environment.ContentRootPath, "lynxserve.db");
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
builder.Services.AddSingleton<UpdateService>();

var configuredPort = TryReadConfiguredPort(databasePath);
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
    var hasUserTables = db.Database
        .SqlQuery<long>($"SELECT COUNT(*) AS \"Value\" FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' AND name <> '__EFMigrationsHistory'")
        .First() > 0;

    if (appliedMigrations.Count == 0 && hasUserTables)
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

    // Hardware-ID Check
    var hardwareIdService = scope.ServiceProvider.GetRequiredService<HardwareIdService>();
    var currentHardwareId = hardwareIdService.GetHardwareId();
    if (!hardwareIdService.ValidateOrRegister(currentHardwareId))
    {
        Console.WriteLine($"Hardware-ID mismatch! Expected: {currentHardwareId}");
        Console.WriteLine("This application is licensed for a different machine.");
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
