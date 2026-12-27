namespace LynxServe.Models;

public enum OrderStatus
{
    Offen = 0,
    InBearbeitung = 1,
    Erledigt = 2,
    Entwurf = 3,
    Storniert = 4
}

public enum TableStatus
{
    Frei,
    Offen,
    Zahlung,
    Erledigt
}

public enum ProductCategory
{
    Speise,
    Getraenk,
    Kaffee,
    Kuchen
}

public class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public ProductCategory Category { get; set; }
    public string? ButtonColor { get; set; }
    public int SortOrder { get; set; }
    public int? StockQuantity { get; set; }
    public int? BaseProductId { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsBaseProduct { get; set; }
}

public class ProductOptionGroup
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool Required { get; set; }
    public bool MultipleSelection { get; set; }
    public List<ProductOption> Options { get; set; } = [];
    public List<ProductOptionGroupAssignment> Assignments { get; set; } = [];
}

public class ProductOptionGroupAssignment
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public int ProductOptionGroupId { get; set; }
    public bool Required { get; set; }
}

public class ProductOption
{
    public int Id { get; set; }
    public int ProductOptionGroupId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal PriceAdjustment { get; set; }
}

public class Order
{
    public int Id { get; set; }
    public int TableNumber { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int? ProductId { get; set; }
    public ProductCategory Category { get; set; }
    public decimal UnitPrice { get; set; }
    public string? OptionsText { get; set; }
    public string? Note { get; set; }
    public bool StockReserved { get; set; }
    public bool Paid { get; set; }
    public int? CreatedByUserId { get; set; }
    public string? CreatedByName { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancellationReason { get; set; }
    public int Quantity { get; set; } = 1;
    public OrderStatus Status { get; set; } = OrderStatus.Entwurf;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? CompletedAt { get; set; }
}

public class TablePayment
{
    public int Id { get; set; }
    public int TableNumber { get; set; }
    public decimal AmountPaid { get; set; }
    public bool PaymentRequested { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

public class TableState
{
    public int TableNumber { get; set; }
    public TableStatus Status { get; set; }
    public decimal Total { get; set; }
    public decimal AmountPaid { get; set; }
    public decimal Remaining => Math.Max(0, Total - AmountPaid);
    public int? OwnerUserId { get; set; }
    public string? OwnerName { get; set; }
    public string? OwnerColor { get; set; }
}

public enum JournalEntryType
{
    Zahlung,
    Stornierung,
    Trinkgeld
}

public class JournalEntry
{
    public int Id { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public int TableNumber { get; set; }
    public JournalEntryType Type { get; set; }
    public decimal Amount { get; set; }
    public int? CreatedByUserId { get; set; }
}

public enum CashBalanceType
{
    Start,
    End,
    Abschoepfung
}

public class UserCashBalance
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public CashBalanceType Type { get; set; }
    public decimal Amount { get; set; }
}

public class ZReport
{
    public int Id { get; set; }
    public int Number { get; set; }
    public DateTime ClosedAt { get; set; }
    public decimal Total { get; set; }
    public decimal TipTotal { get; set; }
    public int PaymentCount { get; set; }
    public decimal CancellationTotal { get; set; }
}

public class ReceiptRecord
{
    public int Id { get; set; }
    public int TableNumber { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public decimal Given { get; set; }
    public decimal Change { get; set; }
    public string ItemsJson { get; set; } = "[]";
}

public class JournalSummary
{
    public DateTime? From { get; set; }
    public decimal Total { get; set; }
    public decimal TipTotal { get; set; }
    public int PaymentCount { get; set; }
    public decimal CancellationTotal { get; set; }
    public List<WaiterBreakdown> ByUser { get; set; } = [];
}

public class WaiterBreakdown
{
    public string UserName { get; set; } = string.Empty;
    public decimal PaymentTotal { get; set; }
    public decimal TipTotal { get; set; }
    public decimal CancellationTotal { get; set; }
}
