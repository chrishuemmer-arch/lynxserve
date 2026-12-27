using LynxServe.Data;
using LynxServe.Models;
using Microsoft.EntityFrameworkCore;

namespace LynxServe.Services;

public class JournalService(IDbContextFactory<OrderDbContext> dbFactory)
{
    public async Task<JournalSummary> GetCurrentSummaryAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var lastClosure = await db.ZReports
            .OrderByDescending(report => report.Number)
            .Select(report => (DateTime?)report.ClosedAt)
            .FirstOrDefaultAsync();
        var entries = await db.JournalEntries
            .AsNoTracking()
            .Where(entry => lastClosure == null || entry.CreatedAt > lastClosure)
            .ToListAsync();

        // Kellner-Aufschlüsselung
        var userIds = entries.Where(e => e.CreatedByUserId.HasValue).Select(e => e.CreatedByUserId!.Value).Distinct().ToList();
        var users = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name);
        var byUser = entries
            .Where(e => e.CreatedByUserId.HasValue)
            .GroupBy(e => e.CreatedByUserId!.Value)
            .Select(g => new WaiterBreakdown
            {
                UserName = users.TryGetValue(g.Key, out var name) ? name : $"Benutzer {g.Key}",
                PaymentTotal = g.Where(e => e.Type == JournalEntryType.Zahlung).Sum(e => e.Amount),
                TipTotal = g.Where(e => e.Type == JournalEntryType.Trinkgeld).Sum(e => e.Amount),
                CancellationTotal = g.Where(e => e.Type == JournalEntryType.Stornierung).Sum(e => e.Amount)
            })
            .OrderByDescending(w => w.PaymentTotal)
            .ToList();

        return new JournalSummary
        {
            From = lastClosure,
            Total = entries
                .Where(entry => entry.Type == JournalEntryType.Zahlung)
                .Sum(entry => entry.Amount),
            TipTotal = entries
                .Where(entry => entry.Type == JournalEntryType.Trinkgeld)
                .Sum(entry => entry.Amount),
            PaymentCount = entries.Count(entry => entry.Type == JournalEntryType.Zahlung),
            CancellationTotal = entries
                .Where(entry => entry.Type == JournalEntryType.Stornierung)
                .Sum(entry => entry.Amount),
            ByUser = byUser
        };
    }

    public async Task RecordPaymentAsync(int tableNumber, decimal amount, int? userId = null)
    {
        if (amount <= 0)
        {
            return;
        }

        await using var db = await dbFactory.CreateDbContextAsync();
        AddPayment(db, tableNumber, amount, userId);
        await db.SaveChangesAsync();
    }

    public void AddPayment(OrderDbContext db, int tableNumber, decimal amount, int? userId = null)
    {
        if (amount > 0)
        {
            db.JournalEntries.Add(new JournalEntry
            {
                TableNumber = tableNumber,
                Type = JournalEntryType.Zahlung,
                Amount = amount,
                CreatedByUserId = userId
            });
        }
    }

    public async Task RecordTipAsync(int tableNumber, decimal amount, int? userId = null)
    {
        if (amount <= 0)
        {
            return;
        }

        await using var db = await dbFactory.CreateDbContextAsync();
        AddTip(db, tableNumber, amount, userId);
        await db.SaveChangesAsync();
    }

    public void AddTip(OrderDbContext db, int tableNumber, decimal amount, int? userId = null)
    {
        if (amount > 0)
        {
            db.JournalEntries.Add(new JournalEntry
            {
                TableNumber = tableNumber,
                Type = JournalEntryType.Trinkgeld,
                Amount = amount,
                CreatedByUserId = userId
            });
        }
    }

    public async Task<decimal> GetExpectedCashBalanceAsync(int userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var lastStart = await db.UserCashBalances
            .Where(b => b.UserId == userId && b.Type == CashBalanceType.Start)
            .OrderByDescending(b => b.CreatedAt)
            .FirstOrDefaultAsync();

        if (lastStart is null)
        {
            return 0;
        }

        var startCutoff = lastStart.CreatedAt;
        var entries = await db.JournalEntries
            .Where(e => e.CreatedByUserId == userId && e.CreatedAt >= startCutoff)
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
            .Where(b => b.UserId == userId && b.Type == CashBalanceType.Abschoepfung && b.CreatedAt >= startCutoff)
            .SumAsync(b => b.Amount);

        var result = lastStart.Amount + payments + tips - cancellations - abschoepfungen;
        return result;
    }

    public async Task<decimal?> GetLastCashBalanceAsync(int userId, CashBalanceType type)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var last = await db.UserCashBalances
            .Where(b => b.UserId == userId && b.Type == type)
            .OrderByDescending(b => b.CreatedAt)
            .FirstOrDefaultAsync();
        return last?.Amount;
    }

    public async Task<ZReport> CreateZReportAsync()
    {
        var summary = await GetCurrentSummaryAsync();
        await using var db = await dbFactory.CreateDbContextAsync();
        var nextNumber = (await db.ZReports.MaxAsync(report => (int?)report.Number) ?? 0) + 1;
        var report = new ZReport
        {
            Number = nextNumber,
            ClosedAt = DateTime.Now,
            Total = summary.Total,
            TipTotal = summary.TipTotal,
            PaymentCount = summary.PaymentCount,
            CancellationTotal = summary.CancellationTotal
        };
        db.ZReports.Add(report);
        await db.SaveChangesAsync();
        return report;
    }

    /// <summary>Letzte Kundenbons für Nachdruck (neueste zuerst).</summary>
    public async Task<List<ReceiptRecord>> GetReceiptsAsync(int take = 20)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Receipts
            .AsNoTracking()
            .OrderByDescending(receipt => receipt.CreatedAt)
            .Take(take)
            .ToListAsync();
    }

    public async Task<List<JournalEntry>> GetEntriesAsync(DateTime? from = null, DateTime? to = null)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var query = db.JournalEntries.AsNoTracking().AsQueryable();

        if (from is not null)
        {
            query = query.Where(entry => entry.CreatedAt >= from.Value);
        }
        if (to is not null)
        {
            var toExclusive = to.Value.Date.AddDays(1);
            query = query.Where(entry => entry.CreatedAt < toExclusive);
        }

        return await query
            .OrderByDescending(entry => entry.CreatedAt)
            .ToListAsync();
    }

    public async Task<List<UserCashBalance>> GetCashBalancesAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.UserCashBalances
            .AsNoTracking()
            .OrderByDescending(entry => entry.CreatedAt)
            .ToListAsync();
    }

    public async Task<bool> UpdateEntryAsync(int id, decimal amount)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var entry = await db.JournalEntries.FindAsync(id);
        if (entry is null || amount <= 0)
        {
            return false;
        }

        entry.Amount = amount;
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteEntryAsync(int id)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var entry = await db.JournalEntries.FindAsync(id);
        if (entry is null)
        {
            return false;
        }

        db.JournalEntries.Remove(entry);
        await db.SaveChangesAsync();
        return true;
    }
}
