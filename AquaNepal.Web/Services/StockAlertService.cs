using AquaNepal.Web.Data;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Products;
using Microsoft.EntityFrameworkCore;

namespace AquaNepal.Web.Services;

public class StockAlertService : IStockAlertService
{
    private readonly ApplicationDbContext _db;
    private readonly IEmailSender _email;
    private readonly ILogger<StockAlertService> _logger;

    public StockAlertService(
        ApplicationDbContext db,
        IEmailSender email,
        ILogger<StockAlertService> logger)
    {
        _db = db;
        _email = email;
        _logger = logger;
    }

    public async Task<ServiceResult> RequestAsync(StockAlertFormViewModel model)
    {
        var email = Trimmed(model.Email);
        var phone = Trimmed(model.Phone);

        if (email is null && phone is null)
        {
            return ServiceResult.Fail("Enter an email address or a phone number so we can reach you.");
        }

        var product = await _db.Products
            .FirstOrDefaultAsync(entry => entry.Id == model.ProductId && entry.IsActive);

        if (product is null)
        {
            return ServiceResult.Fail("That product could not be found.");
        }

        var existing = await _db.StockAlerts
            .Where(alert => alert.ProductId == product.Id &&
                            alert.NotifiedAt == null &&
                            ((email != null && alert.Email == email) ||
                             (phone != null && alert.Phone == phone)))
            .AnyAsync();

        if (!existing)
        {
            _db.StockAlerts.Add(new StockAlert
            {
                ProductId = product.Id,
                Email = email,
                Phone = phone,
                CreatedAt = DateTime.UtcNow
            });

            await _db.SaveChangesAsync();
        }

        return ServiceResult.Ok(
            $"We will let you know when {product.Name} is back in stock.");
    }

    public async Task<IReadOnlyList<AdminStockAlertViewModel>> GetForAdminAsync() =>
        await _db.StockAlerts
            .AsNoTracking()
            .OrderBy(alert => alert.NotifiedAt != null)
            .ThenByDescending(alert => alert.CreatedAt)
            .Select(alert => new AdminStockAlertViewModel
            {
                Id = alert.Id,
                ProductName = alert.Product!.Name,
                ProductSlug = alert.Product.Slug,
                Email = alert.Email,
                Phone = alert.Phone,
                IsNotified = alert.NotifiedAt != null,
                CreatedAt = alert.CreatedAt,
                NotifiedAt = alert.NotifiedAt
            })
            .ToListAsync();

    public async Task<ServiceResult> DeleteAsync(int id)
    {
        var alert = await _db.StockAlerts.FirstOrDefaultAsync(entry => entry.Id == id);

        if (alert is null)
        {
            return ServiceResult.Fail("That stock alert no longer exists.");
        }

        _db.StockAlerts.Remove(alert);
        await _db.SaveChangesAsync();

        return ServiceResult.Ok("Stock alert removed.");
    }

    public async Task<ServiceResult> NotifyRestockedAsync(Product product)
    {
        var pending = await _db.StockAlerts
            .Where(alert => alert.ProductId == product.Id && alert.NotifiedAt == null)
            .ToListAsync();

        if (pending.Count == 0)
        {
            return ServiceResult.Ok("No one is waiting for this product.");
        }

        var sent = 0;

        foreach (var alert in pending.Where(entry => !string.IsNullOrWhiteSpace(entry.Email)))
        {
            var result = await _email.SendAsync(EmailMessage.Text(
                alert.Email!,
                $"{product.Name} is back in stock",
                $"Hello,\n\n{product.Name} is back in stock at AquariaNepal. " +
                "Stock is limited, so call or message us if you would like us to hold one for you.\n\n" +
                "AquariaNepal"));

            if (result.Succeeded)
            {
                alert.NotifiedAt = DateTime.UtcNow;
                sent++;
            }
            else
            {
                _logger.LogInformation(
                    "Stock alert for {ProductId} to {Email} was not sent: {Reason}",
                    product.Id, alert.Email, result.Message);
            }
        }

        if (sent > 0)
        {
            await _db.SaveChangesAsync();
        }

        return ServiceResult.Ok(sent == 0
            ? "Stock returned, but no alert could be emailed. Check the Email settings."
            : $"Notified {sent} waiting customer(s).");
    }

    private static string? Trimmed(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
