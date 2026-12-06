using LynxServe.Data;
using LynxServe.Models;
using Microsoft.EntityFrameworkCore;

namespace LynxServe.Services;

public class StatisticsService(IDbContextFactory<OrderDbContext> dbFactory)
{
    public async Task<DateTime> GetDataStartAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var orderStart = await db.Orders.MinAsync(order => (DateTime?)order.CreatedAt);
        var journalStart = await db.JournalEntries.MinAsync(entry => (DateTime?)entry.CreatedAt);
        var starts = new[] { orderStart, journalStart }.Where(value => value.HasValue).Select(value => value!.Value);
        return starts.Any() ? starts.Min().Date : DateTime.Today;
    }

    public async Task<SalesStats> GetStatsAsync(DateTime from, DateTime to)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var completed = await db.Orders
            .AsNoTracking()
            .Where(order => order.Status == OrderStatus.Erledigt &&
                            (order.CompletedAt ?? order.CreatedAt) >= from &&
                            (order.CompletedAt ?? order.CreatedAt) < to)
            .ToListAsync();
        var cancelled = await db.Orders
            .AsNoTracking()
            .Where(order => order.Status == OrderStatus.Storniert &&
                            order.CancelledAt >= from && order.CancelledAt < to)
            .ToListAsync();
        var tipTotal = await db.JournalEntries
            .AsNoTracking()
            .Where(entry => entry.Type == JournalEntryType.Trinkgeld &&
                            entry.CreatedAt >= from && entry.CreatedAt < to)
            .SumAsync(entry => (decimal?)entry.Amount) ?? 0;

        static decimal Revenue(Order order) => order.UnitPrice * order.Quantity;

        var paid = completed.Where(order => order.Paid).ToList();
        var unpaid = completed.Where(order => !order.Paid).ToList();

        var stats = new SalesStats
        {
            From = from,
            To = to,
            OrderCount = completed.Count,
            UnitCount = completed.Sum(order => order.Quantity),
            Revenue = completed.Sum(Revenue),
            PaidRevenue = paid.Sum(Revenue),
            UnpaidRevenue = unpaid.Sum(Revenue),
            CancellationTotal = cancelled.Sum(Revenue),
            TipTotal = tipTotal
        };

        stats.TopProducts = completed
            .GroupBy(order => order.ProductName)
            .Select(group => new SalesGroup(group.Key, group.Sum(order => order.Quantity), group.Sum(Revenue)))
            .OrderByDescending(group => group.Revenue)
            .Take(15)
            .ToList();

        stats.ByUser = completed
            .GroupBy(order => order.CreatedByName ?? "—")
            .Select(group => new SalesGroup(
                group.Key == "—" ? "Ohne Benutzer" : group.Key,
                group.Sum(order => order.Quantity),
                group.Sum(Revenue)))
            .OrderByDescending(group => group.Revenue)
            .ToList();

        stats.ByCategory = completed
            .GroupBy(order => order.Category)
            .Select(group => new SalesGroup(
                GetCategoryLabel(group.Key),
                group.Sum(order => order.Quantity),
                group.Sum(Revenue)))
            .OrderByDescending(group => group.Revenue)
            .ToList();

        stats.ByTable = completed
            .GroupBy(order => order.TableNumber)
            .Select(group => new SalesGroup(group.Key == 0 ? "Theke" : $"Tisch {group.Key}", group.Sum(order => order.Quantity), group.Sum(Revenue)))
            .OrderByDescending(group => group.Revenue)
            .ToList();

        stats.ByDay = completed
            .GroupBy(order => (order.CompletedAt ?? order.CreatedAt).Date)
            .Select(group => new SalesDay(group.Key, group.Sum(order => order.Quantity), group.Sum(Revenue)))
            .OrderBy(day => day.Day)
            .ToList();

        return stats;
    }

    private static string GetCategoryLabel(ProductCategory category) => category switch
    {
        ProductCategory.Speise => "Speisen",
        ProductCategory.Getraenk => "Getränke",
        ProductCategory.Kaffee => "Kaffee",
        ProductCategory.Kuchen => "Kuchen",
        _ => category.ToString()
    };
}

public class SalesStats
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public int OrderCount { get; set; }
    public int UnitCount { get; set; }
    public decimal Revenue { get; set; }
    public decimal PaidRevenue { get; set; }
    public decimal UnpaidRevenue { get; set; }
    public decimal CancellationTotal { get; set; }
    public decimal TipTotal { get; set; }
    public List<SalesGroup> TopProducts { get; set; } = [];
    public List<SalesGroup> ByUser { get; set; } = [];
    public List<SalesGroup> ByCategory { get; set; } = [];
    public List<SalesGroup> ByTable { get; set; } = [];
    public List<SalesDay> ByDay { get; set; } = [];
}

public sealed record SalesGroup(string Label, int Quantity, decimal Revenue);

public sealed record SalesDay(DateTime Day, int Quantity, decimal Revenue);
