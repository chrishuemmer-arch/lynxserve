using LynxServe.Data;
using LynxServe.Models;
using Microsoft.EntityFrameworkCore;

namespace LynxServe.Services;

public class AdminPinService(IDbContextFactory<OrderDbContext> dbFactory)
{
    private const int SettingsId = 1;

    public async Task<bool> IsConfiguredAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.AdminSettings.AnyAsync(settings => settings.Id == SettingsId);
    }

    public async Task<bool> TrySetInitialPinAsync(string pin)
    {
        if (!PinHasher.IsValidPin(pin))
        {
            return false;
        }

        await using var db = await dbFactory.CreateDbContextAsync();
        if (await db.AdminSettings.AnyAsync(settings => settings.Id == SettingsId))
        {
            return false;
        }

        db.AdminSettings.Add(new AdminSettings
        {
            Id = SettingsId,
            AdminPinHash = PinHasher.Hash(pin)
        });
        try
        {
            await db.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException)
        {
            return false;
        }
    }

    public async Task<bool> VerifyPinAsync(string pin)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.FindAsync(SettingsId);
        if (settings is null)
        {
            return false;
        }

        if (PinHasher.Verify(settings.AdminPinHash, pin, out var needsUpgrade))
        {
            if (needsUpgrade)
            {
                settings.AdminPinHash = PinHasher.Hash(pin);
                await db.SaveChangesAsync();
            }

            return true;
        }

        return false;
    }

    public async Task<bool> ChangePinAsync(string currentPin, string newPin)
    {
        if (!PinHasher.IsValidPin(newPin))
        {
            return false;
        }

        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.FindAsync(SettingsId);
        if (settings is null || !PinHasher.Verify(settings.AdminPinHash, currentPin, out _))
        {
            return false;
        }

        settings.AdminPinHash = PinHasher.Hash(newPin);
        await db.SaveChangesAsync();
        return true;
    }
}
