using AquaNepal.Web.Data;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Products;
using Microsoft.EntityFrameworkCore;

namespace AquaNepal.Web.Services;

public class ProductService : IProductService
{
    private const int ShopPageProductLimit = 200;

    private readonly ApplicationDbContext _db;

    public ProductService(ApplicationDbContext db)
    {
        _db = db;
    }

    // -----------------------------------------------------------------------
    // Public shop
    // -----------------------------------------------------------------------

    public async Task<ShopPageViewModel> GetShopAsync(string? categorySlug, string? query = null)
    {
        var categories = await _db.ProductCategories
            .AsNoTracking()
            .Where(category => category.IsActive)
            .OrderBy(category => category.SortOrder)
            .ThenBy(category => category.Name)
            .Select(category => new ShopCategoryViewModel(
                category.Name,
                category.Slug,
                category.Description,
                category.Icon,
                category.Examples,
                category.ImagePath,
                category.Products.Count(product => product.IsActive)))
            .ToListAsync();

        // A paused category hides its products too, so the grid always matches the
        // category cards above it.
        var products = _db.Products
            .AsNoTracking()
            .Where(product => product.IsActive && product.Category!.IsActive);

        var slug = categorySlug?.Trim();
        var selected = string.IsNullOrEmpty(slug)
            ? null
            : categories.FirstOrDefault(category => string.Equals(
                category.Slug, slug, StringComparison.OrdinalIgnoreCase));

        if (selected is not null)
        {
            products = products.Where(product => product.Category!.Slug == selected.Slug);
        }

        var searchQuery = query?.Trim();

        if (!string.IsNullOrWhiteSpace(searchQuery))
        {
            var terms = searchQuery.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

            foreach (var term in terms)
            {
                var lowered = term.ToLower();
                products = products.Where(product =>
                    product.Name.ToLower().Contains(lowered) ||
                    product.Category!.Name.ToLower().Contains(lowered) ||
                    product.Description.ToLower().Contains(lowered));
            }
        }

        var rows = await products
            .OrderBy(product => product.Category!.Name)
            .ThenBy(product => product.Name)
            .Take(ShopPageProductLimit)
            .Select(product => new ShopProductViewModel
            {
                Id = product.Id,
                Name = product.Name,
                Slug = product.Slug,
                CategoryName = product.Category!.Name,
                Description = product.Description,
                Price = product.Price,
                ImagePath = product.ImagePath,
                StockQuantity = product.StockQuantity
            })
            .ToListAsync();

        return new ShopPageViewModel
        {
            Categories = categories,
            Products = rows,
            SelectedCategorySlug = selected?.Slug,
            SelectedCategoryName = selected?.Name,
            Query = string.IsNullOrWhiteSpace(searchQuery) ? null : searchQuery
        };
    }

    public async Task<ProductPageViewModel?> GetShopProductAsync(string slug, OrderFormViewModel? form = null)
    {
        var product = await _db.Products
            .AsNoTracking()
            .Include(entry => entry.Category)
            .FirstOrDefaultAsync(entry =>
                entry.Slug == slug && entry.IsActive && entry.Category!.IsActive);

        if (product is null)
        {
            return null;
        }

        var page = new ProductPageViewModel
        {
            Id = product.Id,
            Name = product.Name,
            Slug = product.Slug,
            CategoryName = product.Category!.Name,
            Description = product.Description,
            Price = product.Price,
            ImagePath = product.ImagePath,
            Sku = product.Sku,
            StockQuantity = product.StockQuantity,
            Order = form ?? new OrderFormViewModel()
        };

        page.Related = await _db.Products
            .AsNoTracking()
            .Where(entry => entry.IsActive &&
                            entry.CategoryId == product.CategoryId &&
                            entry.Id != product.Id)
            .OrderBy(entry => entry.Name)
            .Take(3)
            .Select(entry => new ShopProductViewModel
            {
                Id = entry.Id,
                Name = entry.Name,
                Slug = entry.Slug,
                CategoryName = entry.Category!.Name,
                Price = entry.Price,
                ImagePath = entry.ImagePath,
                StockQuantity = entry.StockQuantity
            })
            .ToListAsync();

        return page;
    }

    // -----------------------------------------------------------------------
    // Back office
    // -----------------------------------------------------------------------

    public async Task<AdminProductListViewModel> SearchAsync(AdminProductFilter filter)
    {
        var products = _db.Products.AsNoTracking();

        if (!filter.IncludeInactive)
        {
            products = products.Where(product => product.IsActive);
        }

        if (filter.CategoryId is { } categoryId)
        {
            products = products.Where(product => product.CategoryId == categoryId);
        }

        var term = filter.Query?.Trim();

        if (!string.IsNullOrWhiteSpace(term))
        {
            products = products.Where(product =>
                product.Name.Contains(term) ||
                product.Slug.Contains(term) ||
                (product.Sku != null && product.Sku.Contains(term)));
        }

        if (filter.LowStockOnly)
        {
            products = products.Where(product => product.StockQuantity <= product.LowStockThreshold);
        }

        products = filter.Sort switch
        {
            InventorySort.StockLowest => products
                .OrderBy(product => product.StockQuantity)
                .ThenBy(product => product.Name),
            InventorySort.StockHighest => products
                .OrderByDescending(product => product.StockQuantity)
                .ThenBy(product => product.Name),
            _ => products
                .OrderBy(product => product.Category!.Name)
                .ThenBy(product => product.Name)
        };

        var rows = await products
            .Select(product => new AdminProductListItemViewModel
            {
                Id = product.Id,
                Name = product.Name,
                Slug = product.Slug,
                CategoryName = product.Category!.Name,
                Sku = product.Sku,
                Price = product.Price,
                ImagePath = product.ImagePath,
                StockQuantity = product.StockQuantity,
                LowStockThreshold = product.LowStockThreshold,
                IsActive = product.IsActive,
                StockValue = product.StockQuantity * product.StockMovements
                    .Where(movement => movement.Type == StockMovementType.Purchase && movement.UnitCost != null)
                    .OrderByDescending(movement => movement.CreatedAt)
                    .ThenByDescending(movement => movement.Id)
                    .Select(movement => movement.UnitCost!.Value)
                    .FirstOrDefault(),
                LastMovementAt = product.StockMovements
                    .Select(movement => (DateTime?)movement.CreatedAt)
                    .Max()
            })
            .ToListAsync();

        // Whole-inventory figures stay independent of the list filters above, so the
        // cards do not change when someone narrows the table.
        var stock = await _db.Products
            .AsNoTracking()
            .Select(product => new
            {
                product.StockQuantity,
                product.LowStockThreshold,
                product.IsActive,
                Cost = product.StockMovements
                    .Where(movement => movement.Type == StockMovementType.Purchase && movement.UnitCost != null)
                    .OrderByDescending(movement => movement.CreatedAt)
                    .ThenByDescending(movement => movement.Id)
                    .Select(movement => movement.UnitCost!.Value)
                    .FirstOrDefault()
            })
            .ToListAsync();

        var recent = await _db.StockMovements
            .AsNoTracking()
            .OrderByDescending(movement => movement.CreatedAt)
            .ThenByDescending(movement => movement.Id)
            .Take(12)
            .Select(movement => new StockMovementRowViewModel(
                movement.Id,
                movement.ProductId,
                movement.Product!.Name,
                movement.Type,
                movement.Quantity,
                movement.Note,
                movement.CreatedAt))
            .ToListAsync();

        return new AdminProductListViewModel
        {
            Products = rows,
            Filter = filter,
            Categories = await GetCategoriesAsync(),
            TotalCount = rows.Count,
            ActiveCount = stock.Count(entry => entry.IsActive),
            PausedCount = stock.Count(entry => !entry.IsActive),
            LowStockCount = stock.Count(entry => entry.IsActive && entry.StockQuantity <= entry.LowStockThreshold),
            OutOfStockCount = stock.Count(entry => entry.IsActive && entry.StockQuantity == 0),
            TotalUnits = stock.Sum(entry => entry.StockQuantity),
            StockValue = stock.Sum(entry => entry.StockQuantity * entry.Cost),
            RecentMovements = recent
        };
    }

    public async Task<IReadOnlyList<ProductCategoryOptionViewModel>> GetCategoriesAsync() =>
        await _db.ProductCategories
            .AsNoTracking()
            .OrderBy(category => category.SortOrder)
            .ThenBy(category => category.Name)
            .Select(category => new ProductCategoryOptionViewModel(category.Id, category.Name))
            .ToListAsync();

    public async Task<ProductFormViewModel?> GetForEditAsync(int id) =>
        await _db.Products
            .AsNoTracking()
            .Where(product => product.Id == id)
            .Select(product => new ProductFormViewModel
            {
                Id = product.Id,
                Name = product.Name,
                Slug = product.Slug,
                CategoryId = product.CategoryId,
                Description = product.Description,
                Price = product.Price,
                Sku = product.Sku,
                ImagePath = product.ImagePath,
                LowStockThreshold = product.LowStockThreshold,
                IsActive = product.IsActive
            })
            .FirstOrDefaultAsync();

    public async Task<ServiceResult> CreateAsync(ProductFormViewModel model)
    {
        var slug = model.Slug.Trim().ToLowerInvariant();

        if (await _db.Products.AnyAsync(product => product.Slug == slug))
        {
            return ServiceResult.Fail("Another product already uses this slug.");
        }

        if (!await _db.ProductCategories.AnyAsync(category => category.Id == model.CategoryId))
        {
            return ServiceResult.Fail("Choose one of the product categories.");
        }

        var imagePath = Trimmed(model.ImagePath);

        if (imagePath is not null && !ProductImageStorage.IsStoredPath(imagePath))
        {
            return ServiceResult.Fail("That image path is not valid. Choose an image to upload.");
        }

        var product = new Product
        {
            Name = model.Name.Trim(),
            Slug = slug,
            CategoryId = model.CategoryId!.Value,
            Description = model.Description.Trim(),
            Price = model.Price,
            Sku = Trimmed(model.Sku),
            ImagePath = imagePath,
            LowStockThreshold = model.LowStockThreshold,
            IsActive = model.IsActive,
            StockQuantity = 0,
            CreatedAt = DateTime.UtcNow
        };

        _db.Products.Add(product);

        if (model.OpeningStock > 0)
        {
            product.StockQuantity = model.OpeningStock;
            _db.StockMovements.Add(new StockMovement
            {
                Product = product,
                Type = StockMovementType.Purchase,
                Quantity = model.OpeningStock,
                Note = "Opening stock",
                CreatedAt = DateTime.UtcNow
            });
        }

        await _db.SaveChangesAsync();

        return ServiceResult.Ok($"{product.Name} was added to the shop.");
    }

    public async Task<ServiceResult> UpdateAsync(ProductFormViewModel model)
    {
        if (model.Id is null or <= 0)
        {
            return ServiceResult.Fail("That product could not be found.");
        }

        var product = await _db.Products.FirstOrDefaultAsync(entry => entry.Id == model.Id);

        if (product is null)
        {
            return ServiceResult.Fail("That product no longer exists.");
        }

        var slug = model.Slug.Trim().ToLowerInvariant();

        if (await _db.Products.AnyAsync(entry => entry.Slug == slug && entry.Id != product.Id))
        {
            return ServiceResult.Fail("Another product already uses this slug.");
        }

        if (!await _db.ProductCategories.AnyAsync(category => category.Id == model.CategoryId))
        {
            return ServiceResult.Fail("Choose one of the product categories.");
        }

        var imagePath = Trimmed(model.ImagePath);

        if (imagePath is not null && !ProductImageStorage.IsStoredPath(imagePath))
        {
            return ServiceResult.Fail("That image path is not valid. Choose an image to upload.");
        }

        product.Name = model.Name.Trim();
        product.Slug = slug;
        product.CategoryId = model.CategoryId!.Value;
        product.Description = model.Description.Trim();
        product.Price = model.Price;
        product.Sku = Trimmed(model.Sku);

        // No new upload means the existing photo stays on the product.
        product.ImagePath = imagePath ?? product.ImagePath;
        product.LowStockThreshold = model.LowStockThreshold;
        product.IsActive = model.IsActive;
        product.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return ServiceResult.Ok($"{product.Name} was updated.");
    }

    public async Task<ServiceResult> SetActiveAsync(int id, bool isActive)
    {
        var product = await _db.Products.FirstOrDefaultAsync(entry => entry.Id == id);

        if (product is null)
        {
            return ServiceResult.Fail("That product no longer exists.");
        }

        if (product.IsActive == isActive)
        {
            return ServiceResult.Ok($"{product.Name} is already {(isActive ? "on sale" : "hidden")}.");
        }

        product.IsActive = isActive;
        product.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return ServiceResult.Ok(isActive
            ? $"{product.Name} is on sale again."
            : $"{product.Name} was hidden from the shop.");
    }

    public async Task<ServiceResult> DeleteAsync(int id)
    {
        var product = await _db.Products
            .Include(entry => entry.StockMovements)
            .FirstOrDefaultAsync(entry => entry.Id == id);

        if (product is null)
        {
            return ServiceResult.Fail("That product no longer exists.");
        }

        if (await _db.OrderItems.AnyAsync(item => item.ProductId == id))
        {
            return ServiceResult.Fail(
                $"{product.Name} appears on past orders, so it cannot be deleted. Hide it instead to keep that history intact.");
        }

        _db.Products.Remove(product);
        await _db.SaveChangesAsync();

        return ServiceResult.Ok($"{product.Name} was removed from the shop.");
    }

    // -----------------------------------------------------------------------
    // Stock ledger
    // -----------------------------------------------------------------------

    public async Task<StockAdjustmentViewModel?> GetStockAsync(int id)
    {
        var product = await _db.Products
            .AsNoTracking()
            .Where(entry => entry.Id == id)
            .Select(entry => new StockAdjustmentViewModel
            {
                ProductId = entry.Id,
                ProductName = entry.Name,
                CurrentStock = entry.StockQuantity
            })
            .FirstOrDefaultAsync();

        if (product is null)
        {
            return null;
        }

        product.History = await _db.StockMovements
            .AsNoTracking()
            .Where(movement => movement.ProductId == id)
            .OrderByDescending(movement => movement.CreatedAt)
            .ThenByDescending(movement => movement.Id)
            .Take(25)
            .Select(movement => new StockMovementListItemViewModel
            {
                Id = movement.Id,
                Type = movement.Type,
                Change = StockMovementRules.IsIncoming(movement.Type)
                    ? movement.Quantity
                    : -movement.Quantity,
                UnitCost = movement.UnitCost,
                Note = movement.Note,
                Reference = movement.Reference,
                CreatedAt = movement.CreatedAt
            })
            .ToListAsync();

        return product;
    }

    public async Task<ServiceResult> AdjustStockAsync(StockAdjustmentViewModel model, string? userId)
    {
        var product = await _db.Products.FirstOrDefaultAsync(entry => entry.Id == model.ProductId);

        if (product is null)
        {
            return ServiceResult.Fail("That product no longer exists.");
        }

        if (!StockMovementRules.IsManual(model.Type))
        {
            return ServiceResult.Fail(
                "That movement is recorded automatically. Sales are written when an order is confirmed.");
        }

        if (model.Quantity <= 0)
        {
            return ServiceResult.Fail("Enter how many units moved.");
        }

        var incoming = StockMovementRules.IsIncoming(model.Type);

        if (!incoming && model.Quantity > product.StockQuantity)
        {
            return ServiceResult.Fail(
                $"Only {product.StockQuantity} unit(s) of {product.Name} are on the shelf.");
        }

        product.StockQuantity += incoming ? model.Quantity : -model.Quantity;
        product.UpdatedAt = DateTime.UtcNow;

        _db.StockMovements.Add(new StockMovement
        {
            ProductId = product.Id,
            Type = model.Type,
            Quantity = model.Quantity,
            UnitCost = model.Type == StockMovementType.Purchase ? model.UnitCost : null,
            Note = Trimmed(model.Note),
            CreatedByUserId = userId,
            CreatedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();

        return ServiceResult.Ok(
            $"{product.Name} stock is now {product.StockQuantity} unit(s) after " +
            $"{StockMovementRules.Label(model.Type).ToLowerInvariant()} of {model.Quantity}.");
    }

    private static string? Trimmed(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
