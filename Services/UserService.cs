using LynxServe.Data;
using LynxServe.Models;
using Microsoft.EntityFrameworkCore;

namespace LynxServe.Services;

public class UserService(IDbContextFactory<OrderDbContext> dbFactory)
{
    public async Task<List<AppUser>> GetUsersAsync(bool includeInactive = false)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var query = db.Users.AsNoTracking().OrderBy(user => user.Name);
        return await (includeInactive ? query : query.Where(user => user.IsActive)).ToListAsync();
    }

    public async Task<AppUser?> GetUserAsync(int userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Users.AsNoTracking().FirstOrDefaultAsync(user => user.Id == userId);
    }

    public async Task<bool> NameExistsAsync(string name, int? excludeUserId = null)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Users.AnyAsync(user => user.Name == name.Trim() &&
            (excludeUserId == null || user.Id != excludeUserId));
    }

    public async Task<int> CreateAsync(string name, string pin, string backgroundColor)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var user = new AppUser
        {
            Name = name.Trim(),
            PinHash = PinHasher.Hash(pin),
            BackgroundColor = backgroundColor
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }

    public async Task<bool> UpdateAsync(int userId, string name, string backgroundColor)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var user = await db.Users.FindAsync(userId);
        if (user is null)
        {
            return false;
        }

        user.Name = name.Trim();
        user.BackgroundColor = backgroundColor;
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> SetPinAsync(int userId, string pin)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var user = await db.Users.FindAsync(userId);
        if (user is null)
        {
            return false;
        }

        user.PinHash = PinHasher.Hash(pin);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> SetActiveAsync(int userId, bool isActive)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var user = await db.Users.FindAsync(userId);
        if (user is null)
        {
            return false;
        }

        user.IsActive = isActive;
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAsync(int userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var user = await db.Users.FindAsync(userId);
        if (user is null)
        {
            return false;
        }

        db.Users.Remove(user);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> VerifyPinAsync(int userId, string pin)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var user = await db.Users.AsNoTracking()
            .FirstOrDefaultAsync(user => user.Id == userId && user.IsActive);
        return user is not null && PinHasher.Verify(user.PinHash, pin, out _);
    }
}
