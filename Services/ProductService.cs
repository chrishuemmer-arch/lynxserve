using System.Globalization;
using System.Text;
using LynxServe.Data;
using LynxServe.Models;
using Microsoft.EntityFrameworkCore;

namespace LynxServe.Services;

public class ProductService(IDbContextFactory<OrderDbContext> dbFactory, ProductCatalogNotifier catalogNotifier)
{
    public async Task<List<Product>> GetProductsAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Products
            .AsNoTracking()
            .OrderBy(product => product.Category)
            .ThenBy(product => product.SortOrder)
            .ThenBy(product => product.Name)
            .ToListAsync();
    }

    public async Task AddOptionGroupAsync(int productId, string name, bool required, bool multipleSelection)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var group = new ProductOptionGroup
        {
            ProductId = 0,
            Name = name.Trim(),
            Required = required,
            MultipleSelection = multipleSelection
        };
        db.ProductOptionGroups.Add(group);
        await db.SaveChangesAsync();

        if (productId != 0)
        {
            db.ProductOptionGroupAssignments.Add(new ProductOptionGroupAssignment
            {
                ProductId = productId,
                ProductOptionGroupId = group.Id,
                Required = required
            });
            await db.SaveChangesAsync();
        }

        catalogNotifier.NotifyChanged();
    }

    public async Task SetOptionGroupRequiredAsync(int productId, int groupId, bool required)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var group = await db.ProductOptionGroups.FindAsync(groupId);
        if (group is null)
        {
            return;
        }

        if (productId != 0)
        {
            var assignment = await db.ProductOptionGroupAssignments.SingleOrDefaultAsync(item =>
                item.ProductId == productId && item.ProductOptionGroupId == groupId);
            if (assignment is null)
            {
                return;
            }

            assignment.Required = required;
        }
        else
        {
            group.Required = required;
        }

        await db.SaveChangesAsync();
        catalogNotifier.NotifyChanged();
    }

    public async Task SetOptionGroupMultipleSelectionAsync(int groupId, bool multipleSelection)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var group = await db.ProductOptionGroups.FindAsync(groupId);
        if (group is null)
        {
            return;
        }

        group.MultipleSelection = multipleSelection;
        await db.SaveChangesAsync();
        catalogNotifier.NotifyChanged();
    }

    public async Task DeleteOptionGroupAsync(int groupId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var group = await db.ProductOptionGroups.FindAsync(groupId);
        if (group is null)
        {
            return;
        }

        var options = await db.ProductOptions
            .Where(option => option.ProductOptionGroupId == groupId)
            .ToListAsync();
        var assignments = await db.ProductOptionGroupAssignments
            .Where(assignment => assignment.ProductOptionGroupId == groupId)
            .ToListAsync();
        db.ProductOptions.RemoveRange(options);
        db.ProductOptionGroupAssignments.RemoveRange(assignments);
        db.ProductOptionGroups.Remove(group);
        await db.SaveChangesAsync();
        catalogNotifier.NotifyChanged();
    }

    public async Task DeleteOptionAsync(int optionId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var option = await db.ProductOptions.FindAsync(optionId);
        if (option is null)
        {
            return;
        }

        db.ProductOptions.Remove(option);
        await db.SaveChangesAsync();
        catalogNotifier.NotifyChanged();
    }

    public async Task AddOptionAsync(int groupId, string name, decimal priceAdjustment)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        db.ProductOptions.Add(new ProductOption
        {
            ProductOptionGroupId = groupId,
            Name = name.Trim(),
            PriceAdjustment = priceAdjustment
        });
        await db.SaveChangesAsync();
        catalogNotifier.NotifyChanged();
    }

    public async Task<List<ProductOptionGroup>> GetOptionGroupsAsync(int productId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var groups = await db.ProductOptionGroups
            .Include(group => group.Options)
            .Where(group => db.ProductOptionGroupAssignments.Any(assignment =>
                                assignment.ProductId == productId && assignment.ProductOptionGroupId == group.Id))
            .OrderBy(group => group.Id)
            .ToListAsync();
        var assignments = await db.ProductOptionGroupAssignments
            .Where(assignment => assignment.ProductId == productId)
            .ToDictionaryAsync(assignment => assignment.ProductOptionGroupId);

        foreach (var group in groups)
        {
            if (assignments.TryGetValue(group.Id, out var assignment))
            {
                group.Required = assignment.Required;
            }
        }

        return groups;
    }

    public async Task<List<ProductOptionGroup>> GetAllOptionGroupsAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.ProductOptionGroups
            .Include(group => group.Options)
            .OrderBy(group => group.Name)
            .ToListAsync();
    }

    public async Task AssignOptionGroupAsync(int productId, int groupId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        if (await db.ProductOptionGroupAssignments.AnyAsync(assignment =>
                assignment.ProductId == productId && assignment.ProductOptionGroupId == groupId))
        {
            return;
        }

        db.ProductOptionGroupAssignments.Add(new ProductOptionGroupAssignment
        {
            ProductId = productId,
            ProductOptionGroupId = groupId,
            Required = (await db.ProductOptionGroups.FindAsync(groupId))?.Required ?? false
        });
        await db.SaveChangesAsync();
        catalogNotifier.NotifyChanged();
    }

    public async Task RemoveOptionGroupAssignmentAsync(int productId, int groupId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var assignment = await db.ProductOptionGroupAssignments.SingleOrDefaultAsync(item =>
            item.ProductId == productId && item.ProductOptionGroupId == groupId);
        if (assignment is null)
        {
            return;
        }

        db.ProductOptionGroupAssignments.Remove(assignment);
        await db.SaveChangesAsync();
        catalogNotifier.NotifyChanged();
    }

    public async Task SaveAsync(Product product)
    {
        await using var db = await dbFactory.CreateDbContextAsync();

        if (product.Id == 0)
        {
            var nextSortOrder = await db.Products
                .Where(item => item.Category == product.Category)
                .Select(item => (int?)item.SortOrder)
                .MaxAsync() ?? -1;
            db.Products.Add(new Product
            {
                Name = product.Name.Trim(),
                Price = product.Price,
                Category = product.Category,
                ButtonColor = product.ButtonColor,
                SortOrder = nextSortOrder + 1,
                StockQuantity = product.Category is ProductCategory.Speise or ProductCategory.Kuchen ? product.StockQuantity : null,
                BaseProductId = product.BaseProductId,
                IsActive = product.IsActive,
                IsBaseProduct = product.IsBaseProduct
            });
        }
        else
        {
            var existing = await db.Products.FindAsync(product.Id);
            if (existing is null)
            {
                return;
            }

            var oldCategory = existing.Category;
            existing.Name = product.Name.Trim();
            existing.Price = product.Price;
            existing.Category = product.Category;
            existing.ButtonColor = product.ButtonColor;
            existing.StockQuantity = product.Category is ProductCategory.Speise or ProductCategory.Kuchen ? product.StockQuantity : null;
            existing.BaseProductId = product.BaseProductId;
            existing.IsActive = product.IsActive;
            existing.IsBaseProduct = product.IsBaseProduct;
            if (oldCategory != product.Category)
            {
                var nextSortOrder = await db.Products
                    .Where(item => item.Category == product.Category)
                    .Select(item => (int?)item.SortOrder)
                    .MaxAsync() ?? -1;
                existing.SortOrder = nextSortOrder + 1;
            }
            else
            {
                existing.SortOrder = product.SortOrder;
            }
        }

        await db.SaveChangesAsync();
        catalogNotifier.NotifyChanged();
    }

    public async Task SetButtonColorAsync(IReadOnlyCollection<int> productIds, string? color)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var products = await db.Products
            .Where(product => productIds.Contains(product.Id))
            .ToListAsync();
        foreach (var product in products)
        {
            product.ButtonColor = color;
        }

        await db.SaveChangesAsync();
        catalogNotifier.NotifyChanged();
    }

    public async Task SetActiveAsync(IReadOnlyCollection<int> productIds, bool isActive)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var products = await db.Products
            .Where(product => productIds.Contains(product.Id))
            .ToListAsync();
        foreach (var product in products)
        {
            product.IsActive = isActive;
        }

        await db.SaveChangesAsync();
        catalogNotifier.NotifyChanged();
    }

    public async Task DeleteAsync(int productId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var assignments = await db.ProductOptionGroupAssignments
            .Where(assignment => assignment.ProductId == productId)
            .ToListAsync();
        db.ProductOptionGroupAssignments.RemoveRange(assignments);

        var product = await db.Products.FindAsync(productId);
        if (product is not null)
        {
            db.Products.Remove(product);
        }

        await db.SaveChangesAsync();
        catalogNotifier.NotifyChanged();
    }

    public async Task ReorderAsync(ProductCategory category, IReadOnlyList<int> productIds)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var products = await db.Products
            .Where(product => product.Category == category && productIds.Contains(product.Id))
            .ToListAsync();

        for (var index = 0; index < productIds.Count; index++)
        {
            var product = products.FirstOrDefault(item => item.Id == productIds[index]);
            if (product is not null)
            {
                product.SortOrder = index;
            }
        }

        await db.SaveChangesAsync();
        catalogNotifier.NotifyChanged();
    }

    // ── CSV Export / Import ──────────────────────────────────────────────

    public async Task<string> ExportProductsCsvAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var products = await db.Products
            .AsNoTracking()
            .OrderBy(p => p.Category)
            .ThenBy(p => p.SortOrder)
            .ThenBy(p => p.Name)
            .ToListAsync();

        var sb = new StringBuilder();
        sb.AppendLine("Name;Preis;Kategorie;Farbe;Vorrat;Basisartikel;Aktiv;NurBasis");
        foreach (var p in products)
        {
            var baseName = p.BaseProductId.HasValue
                ? products.FirstOrDefault(x => x.Id == p.BaseProductId.Value)?.Name ?? string.Empty
                : string.Empty;
            sb.AppendLine(string.Join(';',
                CsvEscape(p.Name),
                p.Price.ToString("0.00", CultureInfo.InvariantCulture),
                GetCategoryName(p.Category),
                p.ButtonColor ?? string.Empty,
                p.StockQuantity?.ToString() ?? string.Empty,
                CsvEscape(baseName),
                p.IsActive ? "ja" : "nein",
                p.IsBaseProduct ? "ja" : "nein"));
        }
        return sb.ToString();
    }

    public async Task<(int imported, int updated, List<string> errors)> ImportProductsCsvAsync(string csv)
    {
        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length < 2)
        {
            return (0, 0, new List<string> { "Datei ist leer oder enthält nur die Kopfzeile." });
        }

        // Kopfzeile überspringen
        var errors = new List<string>();
        int imported = 0, updated = 0;

        await using var db = await dbFactory.CreateDbContextAsync();
        var existing = await db.Products.ToListAsync();

        // Basisartikel-Namen → IDs auflösen (nach dem Import)
        var pendingBaseRefs = new List<(Product product, string baseName)>();

        for (int i = 1; i < lines.Length; i++)
        {
            var line = lines[i].TrimEnd('\r');
            if (string.IsNullOrWhiteSpace(line)) continue;

            var fields = ParseCsvLine(line);
            if (fields.Count < 8)
            {
                errors.Add($"Zeile {i + 1}: zu wenige Spalten ({fields.Count}/8)");
                continue;
            }

            var name = fields[0].Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                errors.Add($"Zeile {i + 1}: Name leer");
                continue;
            }

            if (!decimal.TryParse(fields[1].Trim().Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var price))
            {
                errors.Add($"Zeile {i + 1} ({name}): ungültiger Preis '{fields[1]}'");
                continue;
            }

            var category = ParseCategory(fields[2].Trim());
            if (category is null)
            {
                errors.Add($"Zeile {i + 1} ({name}): unbekannte Kategorie '{fields[2]}'");
                continue;
            }

            var buttonColor = string.IsNullOrWhiteSpace(fields[3]) ? null : fields[3].Trim();
            int? stock = null;
            if (!string.IsNullOrWhiteSpace(fields[4]) && int.TryParse(fields[4].Trim(), out var s)) stock = s;
            var baseName = fields[5].Trim();
            var isActive = !fields[6].Trim().Equals("nein", StringComparison.OrdinalIgnoreCase);
            var isBaseProduct = fields[7].Trim().Equals("ja", StringComparison.OrdinalIgnoreCase);

            // Match by Name + Category
            var existingProduct = existing.FirstOrDefault(p =>
                p.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && p.Category == category);

            if (existingProduct is not null)
            {
                existingProduct.Price = price;
                existingProduct.ButtonColor = buttonColor;
                existingProduct.StockQuantity = stock;
                existingProduct.IsActive = isActive;
                existingProduct.IsBaseProduct = isBaseProduct;
                existingProduct.BaseProductId = null; // wird später aufgelöst
                updated++;
                if (!string.IsNullOrWhiteSpace(baseName))
                    pendingBaseRefs.Add((existingProduct, baseName));
            }
            else
            {
                var newProduct = new Product
                {
                    Name = name,
                    Price = price,
                    Category = category.Value,
                    ButtonColor = buttonColor,
                    StockQuantity = stock,
                    IsActive = isActive,
                    IsBaseProduct = isBaseProduct,
                    SortOrder = existing.Where(p => p.Category == category).Select(p => (int?)p.SortOrder).Max() + 1 ?? 0
                };
                db.Products.Add(newProduct);
                existing.Add(newProduct);
                imported++;
                if (!string.IsNullOrWhiteSpace(baseName))
                    pendingBaseRefs.Add((newProduct, baseName));
            }
        }

        await db.SaveChangesAsync();

        // Basisartikel-Referenzen auflösen
        foreach (var (product, baseName) in pendingBaseRefs)
        {
            var baseProduct = existing.FirstOrDefault(p =>
                p.Name.Equals(baseName, StringComparison.OrdinalIgnoreCase) && p.Category == product.Category);
            if (baseProduct is not null && baseProduct.Id != product.Id)
            {
                product.BaseProductId = baseProduct.Id;
            }
        }
        if (pendingBaseRefs.Count > 0)
            await db.SaveChangesAsync();

        catalogNotifier.NotifyChanged();
        return (imported, updated, errors);
    }

    private static string GetCategoryName(ProductCategory category) => category switch
    {
        ProductCategory.Speise => "Speise",
        ProductCategory.Getraenk => "Getränk",
        ProductCategory.Kaffee => "Kaffee",
        ProductCategory.Kuchen => "Kuchen",
        _ => category.ToString()
    };

    private static ProductCategory? ParseCategory(string name) => name.Trim().ToLowerInvariant() switch
    {
        "speise" => ProductCategory.Speise,
        "getränk" or "getraenk" => ProductCategory.Getraenk,
        "kaffee" => ProductCategory.Kaffee,
        "kuchen" => ProductCategory.Kuchen,
        _ => null
    };

    private static string CsvEscape(string value)
    {
        if (value.Contains(';') || value.Contains('"') || value.Contains('\n'))
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        return value;
    }

    private static List<string> ParseCsvLine(string line)
    {
        var result = new List<string>();
        var sb = new StringBuilder();
        bool inQuotes = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    sb.Append('"');
                    i++;
                }
                else inQuotes = !inQuotes;
            }
            else if (c == ';' && !inQuotes)
            {
                result.Add(sb.ToString());
                sb.Clear();
            }
            else sb.Append(c);
        }
        result.Add(sb.ToString());
        return result;
    }
}
