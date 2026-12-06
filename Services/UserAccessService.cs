using System.Text.Json;
using LynxServe.Data;
using LynxServe.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.JSInterop;

namespace LynxServe.Services;

public sealed class UserAccessService(UserService userService, IJSRuntime js, IDbContextFactory<OrderDbContext> dbFactory)
{
    private const string SessionKey = "lynxServe.user";

    public UserSession? Current { get; private set; }

    public async Task<bool> AuthenticateAsync(int userId, string pin)
    {
        if (!await userService.VerifyPinAsync(userId, pin))
        {
            return false;
        }

        var user = await userService.GetUserAsync(userId);
        if (user is null)
        {
            return false;
        }

        Current = new UserSession(user.Id, user.Name, user.BackgroundColor);
        await StoreAsync(Current);
        await js.InvokeVoidAsync("lynxServe.setUserColorVariable", Current.BackgroundColor);
        return true;
    }

    public async Task LoadAsync()
    {
        var json = await js.InvokeAsync<string?>("lynxServe.getSessionValue", SessionKey);
        Current = string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize<UserSession>(json);
    }

    public async Task UpdateColorAsync(string backgroundColor)
    {
        if (Current is null || !await userService.UpdateAsync(Current.Id, Current.Name, backgroundColor))
        {
            return;
        }

        Current = Current with { BackgroundColor = backgroundColor };
        await StoreAsync(Current);
        await js.InvokeVoidAsync("lynxServe.setUserColorVariable", backgroundColor);
    }

    public async Task SignOutAsync()
    {
        Current = null;
        await js.InvokeVoidAsync("lynxServe.setSessionValue", SessionKey, "");
        await js.InvokeVoidAsync("lynxServe.setUserColorVariable", "");
    }

    public async Task RecordCashBalanceAsync(int userId, CashBalanceType type, decimal amount)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        db.UserCashBalances.Add(new UserCashBalance
        {
            UserId = userId,
            Type = type,
            Amount = amount
        });
        await db.SaveChangesAsync();
    }

    public async Task<decimal> GetCurrentCashBalanceAsync(int userId)
    {
        return (await GetCashBalanceBreakdownAsync(userId)).Total;
    }

    public async Task<(decimal Start, decimal Payments, decimal Tips, decimal Cancellations, decimal Abschoepfungen, decimal Total)> GetCashBalanceBreakdownAsync(int userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();

        var start = await db.UserCashBalances
            .Where(b => b.UserId == userId && b.Type == CashBalanceType.Start)
            .OrderByDescending(b => b.CreatedAt)
            .FirstOrDefaultAsync();

        if (start is null)
        {
            return (0, 0, 0, 0, 0, 0);
        }

        var entries = await db.JournalEntries
            .Where(e => e.CreatedByUserId == userId && e.CreatedAt >= start.CreatedAt)
            .ToListAsync();

        var payments = entries
            .Where(e => e.Type == JournalEntryType.Zahlung)
            .Sum(e => e.Amount);
        var tips = entries
            .Where(e => e.Type == JournalEntryType.Trinkgeld)
            .Sum(e => e.Amount);
        var cancellations = entries
            .Where(e => e.Type == JournalEntryType.Stornierung)
            .Sum(e => e.Amount);

        var abschoepfungen = await db.UserCashBalances
            .Where(b => b.UserId == userId && b.Type == CashBalanceType.Abschoepfung && b.CreatedAt >= start.CreatedAt)
            .SumAsync(b => b.Amount);

        var total = start.Amount + payments + tips - cancellations - abschoepfungen;
        return (start.Amount, payments, tips, cancellations, abschoepfungen, total);
    }

    private async Task StoreAsync(UserSession session) =>
        await js.InvokeVoidAsync("lynxServe.setSessionValue", SessionKey, JsonSerializer.Serialize(session));
}

public sealed record UserSession(int Id, string Name, string BackgroundColor);
