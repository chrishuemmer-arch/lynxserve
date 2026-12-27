using LynxServe.Data;
using LynxServe.Models;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace LynxServe.Services;

public class OrderService(
    IDbContextFactory<OrderDbContext> dbFactory,
    TableStatusNotifier statusNotifier,
    JournalService journalService,
    ProductCatalogNotifier catalogNotifier)
{
    public async Task AddOrderAsync(int tableNumber, Product product, string? optionsText, string? note, decimal price, int quantity = 1, UserSession? user = null)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        for (var i = 0; i < quantity; i++)
        {
            db.Orders.Add(new Order
            {
                TableNumber = tableNumber,
                ProductId = product.Id,
                ProductName = product.Name,
                Category = product.Category,
                UnitPrice = price,
                OptionsText = optionsText,
                Note = note,
                Status = OrderStatus.Entwurf,
                CreatedByUserId = user?.Id,
                CreatedByName = user?.Name
            });
        }
        await db.SaveChangesAsync();
        statusNotifier.NotifyChanged();
    }

    public async Task AddOrderCopyAsync(Order source, UserSession? user = null)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        db.Orders.Add(new Order
        {
            TableNumber = source.TableNumber,
            ProductId = source.ProductId,
            ProductName = source.ProductName,
            Category = source.Category,
            UnitPrice = source.UnitPrice,
            OptionsText = source.OptionsText,
            Note = source.Note,
            Status = OrderStatus.Entwurf,
            CreatedByUserId = user?.Id,
            CreatedByName = user?.Name
        });
        await db.SaveChangesAsync();
        statusNotifier.NotifyChanged();
    }

    public async Task<(bool Success, List<Order> SentOrders)> CompleteDraftAsync(int tableNumber)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var drafts = await db.Orders
            .Where(order => order.TableNumber == tableNumber && order.Status == OrderStatus.Entwurf)
            .ToListAsync();

        foreach (var group in drafts.Where(order => order.ProductId.HasValue).GroupBy(order => order.ProductId!.Value))
        {
            var product = await db.Products.FindAsync(group.Key);
            if (product is null)
            {
                continue;
            }

            // Wenn der Artikel eine Basis hat, wird der Vorrat von der Basis abgezogen
            var stockProduct = product.BaseProductId.HasValue
                ? await db.Products.FindAsync(product.BaseProductId.Value)
                : product;

            if (stockProduct?.StockQuantity is not null)
            {
                if (stockProduct.StockQuantity < group.Count())
                {
                    return (false, []);
                }

                stockProduct.StockQuantity -= group.Count();
                foreach (var order in group)
                {
                    order.StockReserved = true;
                }
            }
        }

        foreach (var draft in drafts)
        {
            draft.Status = OrderStatus.Offen;
        }

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        statusNotifier.NotifyChanged();
        catalogNotifier.NotifyChanged();
        return (true, drafts);
    }

    public async Task<TableState> GetTableStateAsync(int tableNumber)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var orders = await db.Orders
            .AsNoTracking()
            .Where(order => order.TableNumber == tableNumber &&
                            order.Status != OrderStatus.Storniert &&
                            !order.Paid)
            .ToListAsync();
        var payment = await db.TablePayments
            .AsNoTracking()
            .SingleOrDefaultAsync(payment => payment.TableNumber == tableNumber);

        var total = orders.Sum(order => order.UnitPrice * order.Quantity);
        var owner = await ResolveOwnerAsync(db, orders);
        return new TableState
        {
            TableNumber = tableNumber,
            Status = payment?.PaymentRequested == true && total > 0
                ? TableStatus.Zahlung
                : orders.Count == 0 ? TableStatus.Frei
                : orders.All(order => order.Status == OrderStatus.Erledigt)
                    ? TableStatus.Erledigt
                    : TableStatus.Offen,
            Total = total,
            AmountPaid = payment?.AmountPaid ?? 0,
            OwnerUserId = owner.UserId,
            OwnerName = owner.Name,
            OwnerColor = owner.Color
        };
    }

    private static async Task<(int? UserId, string? Name, string? Color)> ResolveOwnerAsync(
        OrderDbContext db, IReadOnlyCollection<Order> orders)
    {
        var ownerOrder = orders.OrderBy(order => order.CreatedAt).FirstOrDefault();
        if (ownerOrder?.CreatedByUserId is not { } userId || userId <= 0)
        {
            return (ownerOrder?.CreatedByUserId, ownerOrder?.CreatedByName, null);
        }

        var color = await db.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => user.BackgroundColor)
            .FirstOrDefaultAsync();
        return (userId, ownerOrder.CreatedByName, color);
    }

    public async Task ResetOperationalDataAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        db.Orders.RemoveRange(db.Orders);
        db.TablePayments.RemoveRange(db.TablePayments);
        db.JournalEntries.RemoveRange(db.JournalEntries);
        db.ZReports.RemoveRange(db.ZReports);
        await db.SaveChangesAsync();
        statusNotifier.NotifyChanged();
        catalogNotifier.NotifyChanged();
    }

    public async Task<List<TableState>> GetTableStatesAsync(int tableCount)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var orderRows = await db.Orders
            .AsNoTracking()
            .Where(order => order.TableNumber >= 1 && order.TableNumber <= tableCount &&
                            order.Status != OrderStatus.Storniert && !order.Paid)
            .Select(order => new
            {
                order.TableNumber,
                order.UnitPrice,
                order.Quantity,
                order.Status,
                order.CreatedAt,
                order.CreatedByUserId,
                order.CreatedByName
            })
            .ToListAsync();
        var payments = await db.TablePayments
            .AsNoTracking()
            .Where(payment => payment.TableNumber >= 1 && payment.TableNumber <= tableCount)
            .ToListAsync();

        var ordersByTable = orderRows.GroupBy(order => order.TableNumber)
            .ToDictionary(group => group.Key, group => group.ToList());
        var paymentsByTable = payments.ToDictionary(payment => payment.TableNumber);

        var ownerIds = orderRows
            .Where(order => order.CreatedByUserId > 0)
            .Select(order => order.CreatedByUserId!.Value)
            .Distinct()
            .ToList();
        var ownerColors = await db.Users
            .AsNoTracking()
            .Where(user => ownerIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.BackgroundColor);

        var states = new List<TableState>(tableCount);
        for (var tableNumber = 1; tableNumber <= tableCount; tableNumber++)
        {
            var tableOrders = ordersByTable.GetValueOrDefault(tableNumber) ?? [];
            var payment = paymentsByTable.GetValueOrDefault(tableNumber);
            var total = tableOrders.Sum(order => order.UnitPrice * order.Quantity);
            var ownerOrder = tableOrders.OrderBy(order => order.CreatedAt).FirstOrDefault();
            var ownerId = ownerOrder?.CreatedByUserId;
            states.Add(new TableState
            {
                TableNumber = tableNumber,
                Status = payment?.PaymentRequested == true && total > 0
                    ? TableStatus.Zahlung
                    : tableOrders.Count == 0 ? TableStatus.Frei
                    : tableOrders.All(order => order.Status == OrderStatus.Erledigt)
                        ? TableStatus.Erledigt
                        : TableStatus.Offen,
                Total = total,
                AmountPaid = payment?.AmountPaid ?? 0,
                OwnerUserId = ownerId,
                OwnerName = ownerOrder?.CreatedByName,
                OwnerColor = ownerId is > 0 && ownerColors.TryGetValue(ownerId.Value, out var color)
                    ? color
                    : null
            });
        }

        return states;
    }

    public async Task RequestPaymentAsync(int tableNumber)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var payment = await db.TablePayments.SingleOrDefaultAsync(payment => payment.TableNumber == tableNumber);
        if (payment is null)
        {
            db.TablePayments.Add(new TablePayment { TableNumber = tableNumber, PaymentRequested = true });
        }
        else
        {
            payment.PaymentRequested = true;
            payment.UpdatedAt = DateTime.Now;
        }

        await db.SaveChangesAsync();
        statusNotifier.NotifyChanged();
    }

    public async Task CancelPaymentRequestAsync(int tableNumber)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var payment = await db.TablePayments.SingleOrDefaultAsync(payment => payment.TableNumber == tableNumber);
        if (payment is null || !payment.PaymentRequested)
        {
            return;
        }

        payment.PaymentRequested = false;
        payment.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync();
        statusNotifier.NotifyChanged();
    }

    public async Task CancelTableAsync(int tableNumber, string? cancellationReason = null)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var orders = await db.Orders
            .Where(order => order.TableNumber == tableNumber &&
                            order.Status != OrderStatus.Erledigt &&
                            order.Status != OrderStatus.Storniert &&
                            !order.Paid)
            .ToListAsync();

        foreach (var order in orders)
        {
            if (order.Status == OrderStatus.Entwurf)
            {
                // Entwurf (noch nicht abgeschickt) wird verworfen, nicht storniert
                db.Orders.Remove(order);
                continue;
            }

            if (order.StockReserved && order.ProductId.HasValue)
            {
                var product = await db.Products.FindAsync(order.ProductId.Value);
                if (product is not null)
                {
                    // Wenn der Artikel eine Basis hat, wird der Vorrat zur Basis zurückgegeben
                    var stockProduct = product.BaseProductId.HasValue
                        ? await db.Products.FindAsync(product.BaseProductId.Value)
                        : product;

                    if (stockProduct?.StockQuantity is not null)
                    {
                        stockProduct.StockQuantity++;
                    }
                }
            }
            order.Status = OrderStatus.Storniert;
            order.CancelledAt = DateTime.Now;
            order.CancellationReason = cancellationReason ?? "Tisch storniert";
            db.JournalEntries.Add(new JournalEntry
            {
                TableNumber = tableNumber,
                Type = JournalEntryType.Stornierung,
                Amount = order.UnitPrice * order.Quantity
            });
        }

        var payment = await db.TablePayments
            .SingleOrDefaultAsync(payment => payment.TableNumber == tableNumber);
        if (payment is not null)
        {
            db.TablePayments.Remove(payment);
        }

        await db.SaveChangesAsync();
        statusNotifier.NotifyChanged();
        catalogNotifier.NotifyChanged();
    }

    public async Task<decimal?> PayAsync(int tableNumber, decimal given, int? userId = null)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var orders = await db.Orders
            .Where(order => order.TableNumber == tableNumber &&
                            order.Status == OrderStatus.Erledigt &&
                            !order.Paid)
            .ToListAsync();
        var payment = await db.TablePayments.SingleOrDefaultAsync(payment => payment.TableNumber == tableNumber);
        var total = orders.Sum(order => order.UnitPrice * order.Quantity);
        var alreadyPaid = payment?.AmountPaid ?? 0;
        var remaining = total - alreadyPaid;

        if (given <= 0 || given < remaining)
        {
            if (payment is null)
            {
                payment = new TablePayment { TableNumber = tableNumber, PaymentRequested = true };
                db.TablePayments.Add(payment);
            }
            payment.AmountPaid = alreadyPaid + Math.Max(0, given);
            payment.PaymentRequested = true;
            payment.UpdatedAt = DateTime.Now;
            journalService.AddPayment(db, tableNumber, Math.Max(0, given), userId);
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            statusNotifier.NotifyChanged();
            return null;
        }

        var change = given - remaining;
        foreach (var order in orders)
        {
            order.Paid = true;
            order.Status = OrderStatus.Erledigt;
            order.CompletedAt ??= DateTime.Now;
        }
        if (payment is not null)
        {
            db.TablePayments.Remove(payment);
        }

        journalService.AddPayment(db, tableNumber, remaining, userId);
        db.Receipts.Add(new ReceiptRecord
        {
            TableNumber = tableNumber,
            CreatedAt = DateTime.Now,
            Given = given,
            Change = change,
            ItemsJson = SerializeReceiptItems(orders)
        });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        statusNotifier.NotifyChanged();
        return change;
    }

    public async Task<(bool Success, decimal Change)> PaySelectedAsync(
        int tableNumber,
        IReadOnlyCollection<int> orderIds,
        decimal given,
        decimal tip,
        int? userId = null)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var orders = await db.Orders
            .Where(order => order.TableNumber == tableNumber && orderIds.Contains(order.Id) &&
                            order.Status == OrderStatus.Erledigt && !order.Paid)
            .ToListAsync();
        var total = orders.Sum(order => order.UnitPrice * order.Quantity);
        if (orders.Count == 0 || tip < 0 || given < total + tip)
        {
            return (false, 0);
        }

        foreach (var order in orders)
        {
            order.Paid = true;
            order.Status = OrderStatus.Erledigt;
        }

        var remainingOrders = await db.Orders.AnyAsync(order =>
            order.TableNumber == tableNumber &&
            order.Status != OrderStatus.Erledigt &&
            order.Status != OrderStatus.Storniert &&
            !order.Paid);
        var payment = await db.TablePayments.SingleOrDefaultAsync(item => item.TableNumber == tableNumber);
        if (payment is not null && !remainingOrders)
        {
            db.TablePayments.Remove(payment);
        }

        journalService.AddPayment(db, tableNumber, total, userId);
        journalService.AddTip(db, tableNumber, tip, userId);
        db.Receipts.Add(new ReceiptRecord
        {
            TableNumber = tableNumber,
            CreatedAt = DateTime.Now,
            Given = given,
            Change = given - total - tip,
            ItemsJson = SerializeReceiptItems(orders)
        });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        statusNotifier.NotifyChanged();
        return (true, given - total - tip);
    }

    private static string SerializeReceiptItems(IEnumerable<Order> orders) =>
        JsonSerializer.Serialize(orders.Select(order => new
        {
            order.ProductName,
            order.OptionsText,
            order.Note,
            order.Quantity,
            order.UnitPrice
        }));

    public async Task<List<Order>> GetOrdersAsync(bool includeHistory = false, DateTime? from = null, DateTime? to = null, IReadOnlyCollection<ProductCategory>? categories = null)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var query = db.Orders
            .AsNoTracking()
            .Where(order => order.Status != OrderStatus.Entwurf);

        if (categories is not null)
        {
            query = query.Where(order => categories.Contains(order.Category));
        }

        if (!includeHistory)
        {
            var cutoff = DateTime.Now.AddMinutes(-30);
            query = query.Where(order =>
                order.Status == OrderStatus.Offen ||
                order.Status == OrderStatus.InBearbeitung ||
                (order.Status == OrderStatus.Erledigt && order.CompletedAt >= cutoff) ||
                (order.Status == OrderStatus.Storniert && order.CancelledAt >= cutoff));
        }
        else if (from.HasValue && to.HasValue)
        {
            var start = from.Value.Date;
            var end = to.Value.Date.AddDays(1);
            query = query.Where(order => order.CreatedAt >= start && order.CreatedAt < end);
        }

        return await query
            .OrderBy(order => order.Status)
            .ThenBy(order => order.CreatedAt)
            .ToListAsync();
    }

    public async Task<List<Order>> GetOrdersForTableAsync(int tableNumber)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Orders
            .AsNoTracking()
            .Where(order => order.TableNumber == tableNumber &&
                            order.Status != OrderStatus.Storniert &&
                            !order.Paid)
            .OrderBy(order => order.CreatedAt)
            .ToListAsync();
    }

    public async Task<List<Order>> GetUnpaidOrdersAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Orders
            .AsNoTracking()
            .Where(order => order.Status == OrderStatus.Erledigt && !order.Paid)
            .OrderBy(order => order.TableNumber)
            .ThenBy(order => order.CreatedAt)
            .ToListAsync();
    }

    public async Task CancelOneAsync(int tableNumber, int orderId, string? cancellationReason = null)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var order = await db.Orders
            .FirstOrDefaultAsync(order => order.Id == orderId &&
                                          order.TableNumber == tableNumber &&
                                          order.Status != OrderStatus.Storniert &&
                                          !order.Paid);

        if (order is null)
        {
            return;
        }

        if (order.Status == OrderStatus.Entwurf)
        {
            // Entwurf (noch nicht abgeschickt) wird verworfen, nicht storniert
            db.Orders.Remove(order);
            await db.SaveChangesAsync();
            statusNotifier.NotifyChanged();
            catalogNotifier.NotifyChanged();
            return;
        }

        var wasCompleted = order.Status == OrderStatus.Erledigt;
        order.Status = OrderStatus.Storniert;
        order.CancelledAt = DateTime.Now;
        if (wasCompleted)
        {
            order.CancellationReason = cancellationReason ?? "Gast gegangen";
        }
        else if (cancellationReason is not null)
        {
            order.CancellationReason = cancellationReason;
        }
        else if (order.StockReserved && order.ProductId.HasValue)
        {
            var product = await db.Products.FindAsync(order.ProductId.Value);
            if (product is not null)
            {
                // Wenn der Artikel eine Basis hat, wird der Vorrat zur Basis zurückgegeben
                var stockProduct = product.BaseProductId.HasValue
                    ? await db.Products.FindAsync(product.BaseProductId.Value)
                    : product;

                if (stockProduct?.StockQuantity is not null)
                {
                    stockProduct.StockQuantity++;
                }
            }
        }

        db.JournalEntries.Add(new JournalEntry
        {
            TableNumber = tableNumber,
            Type = JournalEntryType.Stornierung,
            Amount = order.UnitPrice * order.Quantity
        });
        await db.SaveChangesAsync();
        statusNotifier.NotifyChanged();
        catalogNotifier.NotifyChanged();
    }

    public async Task SetStatusAsync(int orderId, OrderStatus status)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var order = await db.Orders.FindAsync(orderId);
        if (order is null)
        {
            return;
        }

        order.Status = status;
        order.CompletedAt = status == OrderStatus.Erledigt
            ? order.CompletedAt ?? DateTime.Now
            : null;
        await db.SaveChangesAsync();
        statusNotifier.NotifyChanged();
    }
}
