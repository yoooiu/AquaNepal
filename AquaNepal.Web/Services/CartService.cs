using System.Text.Json;
using AquaNepal.Web.Data;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Cart;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace AquaNepal.Web.Services;

public class CartService : ICartService
{
    private const string SessionKey = "AquaNepal.Cart";
    private readonly ApplicationDbContext _db;
    private readonly IHttpContextAccessor _http;

    public CartService(ApplicationDbContext db, IHttpContextAccessor http)
    {
        _db = db;
        _http = http;
    }

    private ISession Session => _http.HttpContext!.Session;

    private List<CartLine> ReadLines()
    {
        var json = Session.GetString(SessionKey);
        if (string.IsNullOrWhiteSpace(json))
        {
            return new List<CartLine>();
        }

        try
        {
            return JsonSerializer.Deserialize<List<CartLine>>(json) ?? new List<CartLine>();
        }
        catch
        {
            return new List<CartLine>();
        }
    }

    private void WriteLines(List<CartLine> lines)
    {
        Session.SetString(SessionKey, JsonSerializer.Serialize(lines));
    }

    public Task<List<CartLine>> GetLinesAsync() => Task.FromResult(ReadLines());

    public async Task<CartViewModel> GetCartAsync()
    {
        var lines = ReadLines();
        var ids = lines.Select(line => line.ProductId).ToList();

        var products = await _db.Products
            .AsNoTracking()
            .Include(product => product.Category)
            .Where(product => ids.Contains(product.Id) && product.IsActive && product.Category!.IsActive)
            .ToDictionaryAsync(product => product.Id);

        var cart = new CartViewModel();

        foreach (var line in lines)
        {
            if (!products.TryGetValue(line.ProductId, out var product))
            {
                continue;
            }

            var quantity = Math.Clamp(line.Quantity, 1, Math.Max(1, product.StockQuantity));
            cart.Items.Add(new CartItemViewModel
            {
                ProductId = product.Id,
                Slug = product.Slug,
                Name = product.Name,
                ImagePath = product.ImagePath,
                UnitPrice = product.Price,
                Quantity = quantity,
                StockQuantity = product.StockQuantity
            });
        }

        // Drop lines for products that no longer exist or are paused.
        var validIds = products.Keys.ToHashSet();
        var filtered = lines.Where(line => validIds.Contains(line.ProductId)).ToList();
        if (filtered.Count != lines.Count)
        {
            WriteLines(filtered);
        }

        return cart;
    }

    public async Task<ServiceResult> AddAsync(int productId, int quantity)
    {
        if (quantity < 1)
        {
            return ServiceResult.Fail("Choose a quantity of at least 1.");
        }

        var product = await _db.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .FirstOrDefaultAsync(p => p.Id == productId && p.IsActive && p.Category!.IsActive);

        if (product is null)
        {
            return ServiceResult.Fail("That product is no longer available.");
        }

        if (product.StockQuantity < 1)
        {
            return ServiceResult.Fail($"{product.Name} is out of stock.");
        }

        var lines = ReadLines();
        var existing = lines.FirstOrDefault(line => line.ProductId == productId);

        var newQuantity = (existing?.Quantity ?? 0) + quantity;
        if (newQuantity > product.StockQuantity)
        {
            return ServiceResult.Fail($"Only {product.StockQuantity} unit(s) of {product.Name} are available.");
        }

        if (existing is null)
        {
            lines.Add(new CartLine { ProductId = productId, Quantity = quantity });
        }
        else
        {
            existing.Quantity = newQuantity;
        }

        WriteLines(lines);
        return ServiceResult.Ok($"{product.Name} added to your cart.");
    }

    public async Task<ServiceResult> UpdateAsync(int productId, int quantity)
    {
        if (quantity < 1)
        {
            return RemoveInternal(productId)
                ? ServiceResult.Ok("Item removed from your cart.")
                : ServiceResult.Fail("That item is not in your cart.");
        }

        var product = await _db.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == productId);

        if (product is null)
        {
            return ServiceResult.Fail("That product no longer exists.");
        }

        if (quantity > product.StockQuantity)
        {
            return ServiceResult.Fail($"Only {product.StockQuantity} unit(s) of {product.Name} are available.");
        }

        var lines = ReadLines();
        var existing = lines.FirstOrDefault(line => line.ProductId == productId);

        if (existing is null)
        {
            return ServiceResult.Fail("That item is not in your cart.");
        }

        existing.Quantity = quantity;
        WriteLines(lines);
        return ServiceResult.Ok("Cart updated.");
    }

    public Task RemoveAsync(int productId)
    {
        RemoveInternal(productId);
        return Task.CompletedTask;
    }

    private bool RemoveInternal(int productId)
    {
        var lines = ReadLines();
        var removed = lines.RemoveAll(line => line.ProductId == productId) > 0;
        WriteLines(lines);
        return removed;
    }

    public Task ClearAsync()
    {
        Session.Remove(SessionKey);
        return Task.CompletedTask;
    }
}