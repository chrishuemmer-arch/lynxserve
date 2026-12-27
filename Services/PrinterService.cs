using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using LynxServe.Data;
using LynxServe.Models;
using Microsoft.EntityFrameworkCore;

namespace LynxServe.Services;

public class PrinterService(IDbContextFactory<OrderDbContext> dbFactory, ILogger<PrinterService> log)
{
    private const int SettingsId = 1;
    private const int DefaultPort = 9100;
    private static readonly Encoding Win1252 = GetWin1252();

    private static Encoding GetWin1252()
    {
        try
        {
            return Encoding.GetEncoding(1252);
        }
        catch
        {
            return Encoding.Latin1; // Fallback
        }
    }

    public enum PrinterKind
    {
        Kitchen,
        Counter
    }

    public sealed record PrinterEndpoint(string? Ip, int Port)
    {
        public bool IsConfigured => !string.IsNullOrWhiteSpace(Ip);
    }

    public async Task<PrinterEndpoint> GetKitchenEndpointAsync() => await GetEndpointAsync(PrinterKind.Kitchen);

    public async Task<PrinterEndpoint> GetCounterEndpointAsync() => await GetEndpointAsync(PrinterKind.Counter);

    public async Task<bool> IsKitchenConfiguredAsync() => (await GetKitchenEndpointAsync()).IsConfigured;

    public async Task SaveEndpointsAsync(PrinterEndpoint kitchen, PrinterEndpoint counter)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.FindAsync(SettingsId)
            ?? CreateSettings(db);

        settings.KitchenPrinterIp = Normalize(kitchen.Ip);
        settings.KitchenPrinterPort = kitchen.Port;
        settings.CounterPrinterIp = Normalize(counter.Ip);
        settings.CounterPrinterPort = counter.Port;
        await db.SaveChangesAsync();
    }

    public async Task<bool> PrintKitchenOrderAsync(int tableNumber, IReadOnlyList<Order> orders)
    {
        var endpoint = await GetKitchenEndpointAsync();
        if (!endpoint.IsConfigured || orders.Count == 0)
        {
            return false;
        }

        var largeFont = await GetKitchenSlipLargeFontAsync();
        return await SendAsync(endpoint, BuildOrderSlip(tableNumber, orders, largeFont), "Kitchen-Bon");
    }

    private async Task<bool> GetKitchenSlipLargeFontAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == SettingsId);
        return settings?.KitchenSlipLargeFont ?? true; // Standard: groß
    }

    private async Task<bool> GetKitchenSlipReadyExtraMarginAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == SettingsId);
        if (settings?.KitchenSlipReadyExtraMargin.HasValue == true)
        {
            return settings.KitchenSlipReadyExtraMargin.Value;
        }
        // Default: wenn große Schrift an, kein extra Rand (Inhalt ist schon höher)
        return !(settings?.KitchenSlipLargeFont ?? true);
    }

    public async Task<bool> PrintTestAsync(PrinterKind kind)
    {
        var endpoint = kind == PrinterKind.Kitchen
            ? await GetKitchenEndpointAsync()
            : await GetCounterEndpointAsync();
        if (!endpoint.IsConfigured)
        {
            return false;
        }

        var label = kind == PrinterKind.Kitchen ? "KUECHE" : "THEKE";
        return await SendAsync(endpoint, BuildTestSlip(label), $"Testdruck {label}");
    }

    public async Task<bool> PrintUnpaidOrdersAsync(IReadOnlyList<Order> orders)
    {
        if (orders.Count == 0)
        {
            return false;
        }

        // Zuerst Thekendrucker, dann Küchenrucker als Fallback
        var counterEndpoint = await GetCounterEndpointAsync();
        if (counterEndpoint.IsConfigured)
        {
            return await SendAsync(counterEndpoint, BuildUnpaidSlip(orders), "Offene-Bestellungen-Bon");
        }

        var kitchenEndpoint = await GetKitchenEndpointAsync();
        if (kitchenEndpoint.IsConfigured)
        {
            return await SendAsync(kitchenEndpoint, BuildUnpaidSlip(orders), "Offene-Bestellungen-Bon");
        }

        return false;
    }

    private static byte[] BuildUnpaidSlip(IReadOnlyList<Order> orders)
    {
        var builder = new SlipBuilder();
        builder.FeedLines(2);
        builder.CenterBold("       OFFENE BESTELLUNGEN");
        builder.Center(DateTime.Now.ToString("dd.MM.yyyy HH:mm"));
        builder.Rule();
        builder.LeftAlign();

        var groups = orders.GroupBy(order => order.TableNumber);
        foreach (var tableGroup in groups)
        {
            var tableLabel = tableGroup.Key == 0 ? "THEKE" : $"TISCH {tableGroup.Key}";
            builder.CenterBold($"       {tableLabel}");

            var itemGroups = tableGroup.GroupBy(order => new { order.ProductName, order.OptionsText, order.Note });
            foreach (var itemGroup in itemGroups)
            {
                var count = itemGroup.Count();
                var prefix = count > 1 ? $"{count}x " : string.Empty;
                builder.Line($"  {prefix}{itemGroup.Key.ProductName}");
                if (!string.IsNullOrWhiteSpace(itemGroup.Key.OptionsText))
                {
                    builder.Line($"     {itemGroup.Key.OptionsText}");
                }
                if (!string.IsNullOrWhiteSpace(itemGroup.Key.Note))
                {
                    builder.Line($"     W: {itemGroup.Key.Note}");
                }
            }
            builder.Line();
        }

        builder.Rule();
        builder.CenterBold("       SUMME");
        var total = orders.Sum(o => o.UnitPrice * o.Quantity);
        builder.CenterBold($"       {total:C}");
        builder.FeedLines(3);
        builder.Finish();
        return builder.ToArray();
    }

    private async Task<PrinterEndpoint> GetEndpointAsync(PrinterKind kind)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.AdminSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == SettingsId);
        return kind == PrinterKind.Kitchen
            ? new PrinterEndpoint(settings?.KitchenPrinterIp, settings?.KitchenPrinterPort ?? DefaultPort)
            : new PrinterEndpoint(settings?.CounterPrinterIp, settings?.CounterPrinterPort ?? DefaultPort);
    }

    private static AdminSettings CreateSettings(OrderDbContext db)
    {
        var settings = new AdminSettings { Id = SettingsId, AdminPinHash = string.Empty };
        db.AdminSettings.Add(settings);
        return settings;
    }

    private static string? Normalize(string? ip) =>
        string.IsNullOrWhiteSpace(ip) ? null : ip.Trim();

    private async Task<bool> SendAsync(PrinterEndpoint endpoint, byte[] payload, string description)
    {
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(endpoint.Ip!, endpoint.Port).WaitAsync(TimeSpan.FromSeconds(3));
            await using var stream = client.GetStream();
            await stream.WriteAsync(payload);
            await stream.FlushAsync();
            return true;
        }
        catch (Exception e)
        {
            log.LogWarning("{Description} konnte nicht gedruckt werden: {Message}", description, e.Message);
            return false;
        }
    }

    private static byte[] BuildOrderSlip(int tableNumber, IReadOnlyList<Order> orders, bool largeFont = true)
    {
        var builder = new SlipBuilder();
        builder.FeedLines(3); // mehr Platz oben
        builder.CenterBold($"       {(tableNumber == 0 ? "THEKE" : $"TISCH {tableNumber}")}");
        builder.Center(DateTime.Now.ToString("dd.MM.yyyy HH:mm"));

        var allNames = orders.Select(order => order.CreatedByName)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct()
            .ToList();
        if (allNames.Count > 0)
        {
            builder.Center($"       von {string.Join(", ", allNames)}");
        }

        builder.Rule();
        builder.LeftAlign();

        var groups = orders.GroupBy(order => new { order.ProductName, order.OptionsText, order.Note });
        foreach (var group in groups)
        {
            var count = group.Count();
            var prefix = count > 1 ? $"{count}x " : string.Empty;
            if (largeFont)
            {
                builder.LargeLine($"{prefix}{group.Key.ProductName}");
            }
            else
            {
                builder.Line($"{prefix}{group.Key.ProductName}");
            }
            if (!string.IsNullOrWhiteSpace(group.Key.OptionsText))
            {
                builder.Line($"   {group.Key.OptionsText}");
            }
            if (!string.IsNullOrWhiteSpace(group.Key.Note))
            {
                builder.Line($"   W: {group.Key.Note}");
            }
            builder.Line();
        }

        builder.Rule();
        builder.Finish();
        return builder.ToArray();
    }

    public async Task<bool> PrintCancellationAsync(int tableNumber, IReadOnlyList<Order> orders)
    {
        var endpoint = await GetKitchenEndpointAsync();
        if (!endpoint.IsConfigured || orders.Count == 0)
        {
            return false;
        }

        return await SendAsync(endpoint, BuildCancellationSlip(tableNumber, orders), "Storno-Bon");
    }

    public async Task<bool> PrintCustomerReceiptAsync(int tableNumber, IReadOnlyList<Order> orders, decimal given, decimal change)
    {
        var endpoint = await GetCounterEndpointAsync();
        if (!endpoint.IsConfigured || orders.Count == 0)
        {
            return false;
        }

        return await SendAsync(endpoint, BuildCustomerReceiptSlip(tableNumber, orders, given, change), "Kundenbon");
    }

    /// <summary>Druckt einen gespeicherten Kundenbon (Nachdruck aus dem Journal).</summary>
    public async Task<bool> PrintReceiptRecordAsync(ReceiptRecord receipt)
    {
        var orders = JsonSerializer.Deserialize<List<Order>>(receipt.ItemsJson) ?? [];
        return await PrintCustomerReceiptAsync(receipt.TableNumber, orders, receipt.Given, receipt.Change);
    }

    private static byte[] BuildCustomerReceiptSlip(int tableNumber, IReadOnlyList<Order> orders, decimal given, decimal change)
    {
        var builder = new SlipBuilder();
        builder.FeedLines(2);
        builder.CenterBold("       LYNXSERVE");
        builder.CenterBold($"       {(tableNumber == 0 ? "THEKE" : $"TISCH {tableNumber}")}");
        builder.Center(DateTime.Now.ToString("dd.MM.yyyy HH:mm"));
        builder.Rule();
        builder.LeftAlign();

        var groups = orders.GroupBy(order => new { order.ProductName, order.OptionsText, order.Note })
            .Select(g => new
            {
                g.Key,
                Quantity = g.Sum(o => o.Quantity),
                Total = g.Sum(o => o.UnitPrice * o.Quantity)
            });

        foreach (var group in groups)
        {
            var name = group.Quantity > 1 ? $"{group.Quantity}x {group.Key.ProductName}" : group.Key.ProductName;
            builder.Line($"  {name,-28} {group.Total,8:C}");
            if (!string.IsNullOrWhiteSpace(group.Key.OptionsText))
            {
                builder.Line($"     {group.Key.OptionsText}");
            }
            if (!string.IsNullOrWhiteSpace(group.Key.Note))
            {
                builder.Line($"     W: {group.Key.Note}");
            }
        }

        var total = groups.Sum(g => g.Total);
        builder.Rule();
        builder.Line($"  {"SUMME",-28} {total,8:C}");
        builder.Line($"  {"Gegeben",-28} {given,8:C}");
        builder.Line($"  {"Rückgeld",-28} {change,8:C}");
        builder.FeedLines(3);
        builder.Finish();
        return builder.ToArray();
    }

    public async Task<bool> PrintReadySlipAsync(Order order)
    {
        var endpoint = await GetKitchenEndpointAsync();
        if (!endpoint.IsConfigured)
        {
            return false;
        }

        var largeFont = await GetKitchenSlipLargeFontAsync();
        var extraMargin = await GetKitchenSlipReadyExtraMarginAsync();
        return await SendAsync(endpoint, BuildReadySlip(order, largeFont, extraMargin), "Bereit-Bon");
    }

    private static byte[] BuildReadySlip(Order order, bool largeFont = true, bool extraMargin = true)
    {
        var builder = new SlipBuilder();
        if (largeFont)
        {
            builder.LargeLine($"       {(order.TableNumber == 0 ? "THEKE" : $"TISCH {order.TableNumber}")}");
            builder.LargeLine($"       {order.ProductName}");
        }
        else
        {
            builder.CenterBold($"       {(order.TableNumber == 0 ? "THEKE" : $"TISCH {order.TableNumber}")}");
            builder.CenterBold($"       {order.ProductName}");
        }
        if (!string.IsNullOrWhiteSpace(order.OptionsText))
        {
            builder.Center($"       {order.OptionsText}");
        }
        if (!string.IsNullOrWhiteSpace(order.Note))
        {
            builder.Center($"       W: {order.Note}");
        }
        builder.Center(DateTime.Now.ToString("HH:mm"));
        if (extraMargin)
        {
            builder.FeedLines(6); // 1,5cm extra Papier zum Abreißen
        }
        builder.Finish();
        return builder.ToArray();
    }

    private static byte[] BuildCancellationSlip(int tableNumber, IReadOnlyList<Order> orders)
    {
        var builder = new SlipBuilder();
        builder.FeedLines(3);
        builder.CenterBold("       STORNIERUNG");
        builder.CenterBold($"       {(tableNumber == 0 ? "THEKE" : $"TISCH {tableNumber}")}");
        builder.Center(DateTime.Now.ToString("dd.MM.yyyy HH:mm"));

        var allNames = orders.Select(order => order.CreatedByName)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct()
            .ToList();
        if (allNames.Count > 0)
        {
            builder.Center($"       von {string.Join(", ", allNames)}");
        }

        builder.Rule();
        builder.LeftAlign();

        var groups = orders.GroupBy(order => new { order.ProductName, order.OptionsText, order.Note });
        foreach (var group in groups)
        {
            var count = group.Count();
            var prefix = count > 1 ? $"{count}x " : string.Empty;
            builder.LargeLine($"{prefix}{group.Key.ProductName}");
            if (!string.IsNullOrWhiteSpace(group.Key.OptionsText))
            {
                builder.Line($"   {group.Key.OptionsText}");
            }
            if (!string.IsNullOrWhiteSpace(group.Key.Note))
            {
                builder.Line($"   W: {group.Key.Note}");
            }
            builder.Line();
        }

        builder.Rule();
        builder.Finish();
        return builder.ToArray();
    }

    private static byte[] BuildTestSlip(string label)
    {
        var builder = new SlipBuilder();
        builder.CenterBold("       LYNXSERVE");
        builder.CenterBold("       TESTDRUCK");
        builder.Center($"       {label}");
        builder.Center(DateTime.Now.ToString("dd.MM.yyyy HH:mm"));
        builder.Rule();
        builder.Line("Drucker ist erreichbar.");
        builder.Finish();
        return builder.ToArray();
    }

    private sealed class SlipBuilder
    {
        private readonly MemoryStream stream = new();

        public SlipBuilder()
        {
            Cmd(0x1B, 0x40);       // ESC @ - Initialisieren
            Cmd(0x1B, 0x74, 0x10); // ESC t 16 - Codepage WPC1252 (Windows-1252, mit Euro + Umlaute)
        }

        public void CenterBold(string text)
        {
            Cmd(0x1B, 0x61, 0x01); // zentriert
            Cmd(0x1B, 0x45, 0x01); // fett
            Line(text);
            Cmd(0x1B, 0x45, 0x00);
        }

        public void Center(string text)
        {
            Cmd(0x1B, 0x61, 0x01);
            Line(text);
        }

        public void LeftAlign() => Cmd(0x1B, 0x61, 0x00);

        public void LargeLine(string raw)
        {
            Cmd(0x1B, 0x21, 0x30); // doppelte Breite + doppelte Höhe
            Line(raw);
            Cmd(0x1B, 0x21, 0x00); // zurücksetzen
        }

        public void Rule() => Line("----------------------------------------");

        public void FeedLines(int count)
        {
            for (var i = 0; i < count; i++)
            {
                stream.WriteByte((byte)'\n');
            }
        }

        public void Line(string raw = "")
        {
            var bytes = Win1252.GetBytes(raw);
            stream.Write(bytes, 0, bytes.Length);
            stream.WriteByte((byte)'\n');
        }

        public void Finish()
        {
            for (var i = 0; i < 3; i++)
            {
                stream.WriteByte((byte)'\n');
            }
            Cmd(0x1D, 0x56, 0x01); // GS V 1 - Teilschnitt
        }

        public byte[] ToArray() => stream.ToArray();

        private void Cmd(params int[] bytes)
        {
            foreach (var b in bytes)
            {
                stream.WriteByte((byte)b);
            }
        }
    }
}
