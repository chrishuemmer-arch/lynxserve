namespace LynxServe.Models;

public class AdminSettings
{
    public int Id { get; set; }
    public string AdminPinHash { get; set; } = string.Empty;
    public string? KitchenPrinterIp { get; set; }
    public int? KitchenPrinterPort { get; set; }
    public string? CounterPrinterIp { get; set; }
    public int? CounterPrinterPort { get; set; }
    public int? Port { get; set; }
    public int? TableCount { get; set; }
    public int? TableColumns { get; set; }
    public bool? ShowCounterButton { get; set; }
    public bool? ShowTableOwnerColor { get; set; }
    public bool? RestrictTableCloseToOwner { get; set; }
    public string? CompanyColor { get; set; }
    public bool? KitchenSlipLargeFont { get; set; }
    public bool? KitchenSlipReadyExtraMargin { get; set; }
    public decimal? MaxCashPerWaiter { get; set; }
    public bool? EnableOrderReadySound { get; set; }
    public bool? PrintCustomerReceipt { get; set; }
    public string? HardwareId { get; set; }
}
