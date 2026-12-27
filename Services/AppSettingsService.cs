using LynxServe.Data;
using LynxServe.Models;
using Microsoft.EntityFrameworkCore;

namespace LynxServe.Services;

public class AppSettingsService(IDbContextFactory<OrderDbContext> dbFactory)
{
    private const int SettingsId = 1;

    public async Task<int?> GetPortAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == SettingsId);
        return settings?.Port;
    }

    public async Task SetPortAsync(int? port)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.FindAsync(SettingsId);
        if (settings is null)
        {
            settings = new AdminSettings { Id = SettingsId, AdminPinHash = string.Empty };
            db.AdminSettings.Add(settings);
        }

        settings.Port = port;
        await db.SaveChangesAsync();
    }

    public async Task<int> GetTableCountAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == SettingsId);
        return settings?.TableCount ?? 5;
    }

    public async Task SetTableCountAsync(int count)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.FindAsync(SettingsId);
        if (settings is null)
        {
            settings = new AdminSettings { Id = SettingsId, AdminPinHash = string.Empty };
            db.AdminSettings.Add(settings);
        }

        settings.TableCount = count;
        await db.SaveChangesAsync();
    }

    public async Task<int> GetTableColumnsAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == SettingsId);
        return settings?.TableColumns ?? 2;
    }

    public async Task SetTableColumnsAsync(int columns)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.FindAsync(SettingsId);
        if (settings is null)
        {
            settings = new AdminSettings { Id = SettingsId, AdminPinHash = string.Empty };
            db.AdminSettings.Add(settings);
        }

        settings.TableColumns = columns;
        await db.SaveChangesAsync();
    }

    public async Task<bool> GetShowCounterButtonAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == SettingsId);
        return settings?.ShowCounterButton ?? false;
    }

    public async Task SetShowCounterButtonAsync(bool show)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.FindAsync(SettingsId);
        if (settings is null)
        {
            settings = new AdminSettings { Id = SettingsId, AdminPinHash = string.Empty };
            db.AdminSettings.Add(settings);
        }

        settings.ShowCounterButton = show;
        await db.SaveChangesAsync();
    }

    public async Task<bool> GetShowTableOwnerColorAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == SettingsId);
        return settings?.ShowTableOwnerColor ?? false;
    }

    public async Task SetShowTableOwnerColorAsync(bool show)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.FindAsync(SettingsId);
        if (settings is null)
        {
            settings = new AdminSettings { Id = SettingsId, AdminPinHash = string.Empty };
            db.AdminSettings.Add(settings);
        }

        settings.ShowTableOwnerColor = show;
        await db.SaveChangesAsync();
    }

    public async Task<bool> GetRestrictTableCloseToOwnerAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == SettingsId);
        return settings?.RestrictTableCloseToOwner ?? false;
    }

    public async Task SetRestrictTableCloseToOwnerAsync(bool restrict)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.FindAsync(SettingsId);
        if (settings is null)
        {
            settings = new AdminSettings { Id = SettingsId, AdminPinHash = string.Empty };
            db.AdminSettings.Add(settings);
        }

        settings.RestrictTableCloseToOwner = restrict;
        await db.SaveChangesAsync();
    }

    public async Task<string?> GetCompanyColorAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == SettingsId);
        return settings?.CompanyColor;
    }

    public async Task SetCompanyColorAsync(string? color)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.FindAsync(SettingsId);
        if (settings is null)
        {
            settings = new AdminSettings { Id = SettingsId, AdminPinHash = string.Empty };
            db.AdminSettings.Add(settings);
        }

        settings.CompanyColor = color;
        await db.SaveChangesAsync();
    }

    public async Task<bool> GetKitchenSlipLargeFontAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == SettingsId);
        return settings?.KitchenSlipLargeFont ?? true;
    }

    public async Task SetKitchenSlipLargeFontAsync(bool large)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.FindAsync(SettingsId);
        if (settings is null)
        {
            settings = new AdminSettings { Id = SettingsId, AdminPinHash = string.Empty };
            db.AdminSettings.Add(settings);
        }

        settings.KitchenSlipLargeFont = large;
        await db.SaveChangesAsync();
    }

    public async Task<bool?> GetKitchenSlipReadyExtraMarginAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == SettingsId);
        return settings?.KitchenSlipReadyExtraMargin;
    }

    public async Task SetKitchenSlipReadyExtraMarginAsync(bool? extra)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.FindAsync(SettingsId);
        if (settings is null)
        {
            settings = new AdminSettings { Id = SettingsId, AdminPinHash = string.Empty };
            db.AdminSettings.Add(settings);
        }

        settings.KitchenSlipReadyExtraMargin = extra;
        await db.SaveChangesAsync();
    }

    public async Task<decimal?> GetMaxCashPerWaiterAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == SettingsId);
        return settings?.MaxCashPerWaiter;
    }

    public async Task SetMaxCashPerWaiterAsync(decimal? max)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.FindAsync(SettingsId);
        if (settings is null)
        {
            settings = new AdminSettings { Id = SettingsId, AdminPinHash = string.Empty };
            db.AdminSettings.Add(settings);
        }

        settings.MaxCashPerWaiter = max;
        await db.SaveChangesAsync();
    }

    public async Task<bool> GetEnableOrderReadySoundAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == SettingsId);
        return settings?.EnableOrderReadySound ?? true;
    }

    public async Task SetEnableOrderReadySoundAsync(bool enabled)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.FindAsync(SettingsId);
        if (settings is null)
        {
            settings = new AdminSettings { Id = SettingsId, AdminPinHash = string.Empty };
            db.AdminSettings.Add(settings);
        }

        settings.EnableOrderReadySound = enabled;
        await db.SaveChangesAsync();
    }

    public async Task<bool> GetPrintCustomerReceiptAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == SettingsId);
        return settings?.PrintCustomerReceipt ?? false;
    }

    public async Task SetPrintCustomerReceiptAsync(bool enabled)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.FindAsync(SettingsId);
        if (settings is null)
        {
            settings = new AdminSettings { Id = SettingsId, AdminPinHash = string.Empty };
            db.AdminSettings.Add(settings);
        }

        settings.PrintCustomerReceipt = enabled;
        await db.SaveChangesAsync();
    }
}
