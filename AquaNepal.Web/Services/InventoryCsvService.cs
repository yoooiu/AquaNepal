using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using AquaNepal.Web.Data;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Products;
using Microsoft.EntityFrameworkCore;

namespace AquaNepal.Web.Services;

public partial class InventoryCsvService : IInventoryCsvService
{
    private const string Header =
        "Slug,Name,Category,Price,Description,StockQuantity,LowStockThreshold,Sku,IsActive";

    private readonly ApplicationDbContext _db;

    public InventoryCsvService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<byte[]> ExportAsync()
    {
        var products = await _db.Products
            .AsNoTracking()
            .Include(product => product.Category)
            .OrderBy(product => product.Category!.Name)
            .ThenBy(product => product.Name)
            .ToListAsync();

        var csv = new StringBuilder();
        csv.AppendLine(Header);

        foreach (var product in products)
        {
            csv.AppendLine(string.Join(",",
                Field(product.Slug),
                Field(product.Name),
                Field(product.Category!.Name),
                product.Price.ToString("0.##", CultureInfo.InvariantCulture),
                Field(product.Description),
                product.StockQuantity.ToString(CultureInfo.InvariantCulture),
                product.LowStockThreshold.ToString(CultureInfo.InvariantCulture),
                Field(product.Sku),
                product.IsActive ? "true" : "false"));
        }

        return Encoding.UTF8.GetBytes(csv.ToString());
    }

    public async Task<InventoryImportResult> ImportAsync(Stream stream)
    {
        var result = new InventoryImportResult();
        var rows = await ReadRowsAsync(stream);

        if (rows.Count == 0)
        {
            result.Errors.Add("The file is empty.");
            return result;
        }

        var header = rows[0].Select(value => value.Trim().ToLowerInvariant()).ToList();
        var required = new[] { "slug", "name", "category", "price", "description", "stockquantity" };

        foreach (var column in required.Where(column => !header.Contains(column)))
        {
            result.Errors.Add($"The file is missing the '{column}' column.");
        }

        if (result.Errors.Count > 0)
        {
            return result;
        }

        var categories = await _db.ProductCategories.ToListAsync();
        var existing = await _db.Products.ToDictionaryAsync(product => product.Slug);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pending = new List<(Product Product, int NewStock, bool IsNew)>();
        var movements = new List<StockMovement>();

        for (var index = 1; index < rows.Count; index++)
        {
            var row = rows[index];

            if (row.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            var line = index + 1;
            string Value(string column)
            {
                var position = header.IndexOf(column);
                return position >= 0 && position < row.Count ? row[position].Trim() : string.Empty;
            }

            var slug = Value("slug").ToLowerInvariant();
            var name = Value("name");
            var categoryName = Value("category");
            var priceText = Value("price");
            var description = Value("description");
            var stockText = Value("stockquantity");
            var thresholdText = Value("lowstockthreshold");
            var sku = Value("sku");
            var activeText = Value("isactive");

            if (!SlugPattern().IsMatch(slug))
            {
                result.Errors.Add($"Line {line}: '{slug}' is not a valid slug (lowercase letters, numbers and dashes).");
                continue;
            }

            if (!seen.Add(slug))
            {
                result.Errors.Add($"Line {line}: the slug '{slug}' appears more than once in this file.");
                continue;
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                result.Errors.Add($"Line {line}: enter the product name.");
                continue;
            }

            if (!decimal.TryParse(priceText, NumberStyles.Number, CultureInfo.InvariantCulture, out var price) ||
                price < 0 || price > 1_000_000)
            {
                result.Errors.Add($"Line {line}: enter a price between 0 and 1,000,000.");
                continue;
            }

            if (!int.TryParse(stockText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var stock) ||
                stock < 0 || stock > 100_000)
            {
                result.Errors.Add($"Line {line}: enter stock between 0 and 100,000.");
                continue;
            }

            var threshold = 0;

            if (!string.IsNullOrWhiteSpace(thresholdText) &&
                (!int.TryParse(thresholdText, NumberStyles.Integer, CultureInfo.InvariantCulture, out threshold) ||
                 threshold < 0 || threshold > 10_000))
            {
                result.Errors.Add($"Line {line}: enter a low-stock level between 0 and 10,000.");
                continue;
            }

            var category = categories.FirstOrDefault(entry =>
                string.Equals(entry.Name, categoryName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(entry.Slug, categoryName, StringComparison.OrdinalIgnoreCase));

            if (category is null)
            {
                result.Errors.Add($"Line {line}: no category matches '{categoryName}'.");
                continue;
            }

            var isActive = !string.Equals(activeText, "false", StringComparison.OrdinalIgnoreCase) &&
                           activeText != "0";

            if (existing.TryGetValue(slug, out var product))
            {
                var difference = stock - product.StockQuantity;

                product.Name = name;
                product.CategoryId = category.Id;
                product.Price = price;

                if (!string.IsNullOrWhiteSpace(description))
                {
                    product.Description = description;
                }
                product.LowStockThreshold = threshold;
                product.Sku = string.IsNullOrWhiteSpace(sku) ? null : sku;
                product.IsActive = isActive;
                product.UpdatedAt = DateTime.UtcNow;

                if (difference != 0)
                {
                    product.StockQuantity = stock;

                    movements.Add(new StockMovement
                    {
                        ProductId = product.Id,
                        Type = difference > 0 ? StockMovementType.Purchase : StockMovementType.Adjustment,
                        Quantity = Math.Abs(difference),
                        Note = "CSV inventory import",
                        CreatedAt = DateTime.UtcNow
                    });
                }

                pending.Add((product, stock, false));
            }
            else
            {
                if (string.IsNullOrWhiteSpace(description))
                {
                    result.Errors.Add($"Line {line}: new products need a description.");
                    continue;
                }

                var created = new Product
                {
                    Slug = slug,
                    Name = name,
                    CategoryId = category.Id,
                    Price = price,
                    Description = description,
                    StockQuantity = stock,
                    LowStockThreshold = threshold,
                    Sku = string.IsNullOrWhiteSpace(sku) ? null : sku,
                    IsActive = isActive,
                    CreatedAt = DateTime.UtcNow
                };

                _db.Products.Add(created);
                pending.Add((created, stock, true));
            }
        }

        if (result.Errors.Count > 0)
        {
            return result;
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();

        try
        {
            await _db.SaveChangesAsync();

            foreach (var movement in movements)
            {
                _db.StockMovements.Add(movement);
            }

            foreach (var item in pending.Where(entry => entry.IsNew && entry.NewStock > 0))
            {
                _db.StockMovements.Add(new StockMovement
                {
                    ProductId = item.Product.Id,
                    Type = StockMovementType.Purchase,
                    Quantity = item.NewStock,
                    Note = "Opening stock from CSV import",
                    CreatedAt = DateTime.UtcNow
                });
            }

            await _db.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync();
            result.Errors.Add("Nothing was imported because the database rejected one of the rows.");
            return result;
        }

        result.Created = pending.Count(entry => entry.IsNew);
        result.Updated = pending.Count(entry => !entry.IsNew);

        return result;
    }

    private static async Task<List<List<string>>> ReadRowsAsync(Stream stream)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var text = await reader.ReadToEndAsync();
        return Parse(text);
    }

    /// <summary>A small RFC-4180 parser: quoted fields, escaped quotes and newlines inside quotes.</summary>
    private static List<List<string>> Parse(string text)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        var quoted = false;

        for (var i = 0; i < text.Length; i++)
        {
            var character = text[i];

            if (quoted)
            {
                if (character == '"' && i + 1 < text.Length && text[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else if (character == '"')
                {
                    quoted = false;
                }
                else
                {
                    field.Append(character);
                }

                continue;
            }

            switch (character)
            {
                case '"':
                    quoted = true;
                    break;
                case ',':
                    row.Add(field.ToString());
                    field.Clear();
                    break;
                case '\r':
                    break;
                case '\n':
                    row.Add(field.ToString());
                    field.Clear();
                    rows.Add(row);
                    row = new List<string>();
                    break;
                default:
                    field.Append(character);
                    break;
            }
        }

        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            rows.Add(row);
        }

        return rows;
    }

    private static string Field(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r')
            ? '"' + value.Replace("\"", "\"\"") + '"'
            : value;
    }

    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$")]
    private static partial Regex SlugPattern();
}
