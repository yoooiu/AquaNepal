using System.Security.Claims;
using System.Text;
using AquaNepal.Web.Models;
using AquaNepal.Web.Models.ViewModels.Products;
using AquaNepal.Web.Security;
using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace AquaNepal.Web.Areas.Admin.Controllers;

/// <summary>
/// The shop's inventory: what is for sale, how many units are on the shelf, and
/// the ledger of purchases, corrections, returns and sales that changed them.
/// </summary>
[Area("Admin")]
[Authorize(Roles = AppRoles.ProductManagement)]
public class InventoryController : Controller
{
    private readonly IProductService _products;
    private readonly IProductImageStorage _images;
    private readonly IInventoryCsvService _csv;
    private readonly IEmailSender _email;
    private readonly IOptions<SiteInfo> _site;
    private readonly IOptions<EmailSettings> _emailSettings;
    private readonly IStockAlertService _stockAlerts;

    public InventoryController(
        IProductService products,
        IProductImageStorage images,
        IInventoryCsvService csv,
        IEmailSender email,
        IOptions<SiteInfo> site,
        IOptions<EmailSettings> emailSettings,
        IStockAlertService stockAlerts)
    {
        _products = products;
        _images = images;
        _csv = csv;
        _email = email;
        _site = site;
        _emailSettings = emailSettings;
        _stockAlerts = stockAlerts;
    }

    [HttpGet]
    public async Task<IActionResult> Export()
    {
        var bytes = await _csv.ExportAsync();
        return File(bytes, "text/csv", $"aquanepal-inventory-{DateTime.Now:yyyyMMdd}.csv");
    }

    [HttpGet]
    public IActionResult Import() => View(new InventoryImportViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Import(InventoryImportViewModel model)
    {
        if (model.File is null || model.File.Length == 0)
        {
            ModelState.AddModelError(nameof(model.File), "Choose a CSV file to import.");
            return View(model);
        }

        await using var stream = model.File.OpenReadStream();
        var result = await _csv.ImportAsync(stream);
        model.Result = result;

        if (result.Succeeded)
        {
            TempData["Success"] = $"Imported {result.Updated} updated and {result.Created} new product(s).";
            return RedirectToAction(nameof(Index));
        }

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> LowStock()
    {
        var recipient = string.IsNullOrWhiteSpace(_emailSettings.Value.AdminAddress)
            ? _site.Value.Email
            : _emailSettings.Value.AdminAddress!;

        return View(new LowStockDigestViewModel
        {
            Products = await _products.SearchAsync(new AdminProductFilter
            {
                IncludeInactive = true,
                LowStockOnly = true,
                Sort = InventorySort.StockLowest,
                PageSize = 100
            }),
            Recipient = recipient,
            EmailConfigured = _emailSettings.Value.Enabled
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendLowStockDigest()
    {
        var model = await _products.SearchAsync(new AdminProductFilter
        {
            IncludeInactive = true,
            LowStockOnly = true,
            Sort = InventorySort.StockLowest,
            PageSize = 100
        });

        var recipient = string.IsNullOrWhiteSpace(_emailSettings.Value.AdminAddress)
            ? _site.Value.Email
            : _emailSettings.Value.AdminAddress!;

        var body = new StringBuilder();
        body.AppendLine("Products at or below their low-stock level:");
        body.AppendLine();

        foreach (var product in model.Products)
        {
            body.AppendLine($"- {product.Name} ({product.CategoryName}): {product.StockQuantity} left, low level {product.LowStockThreshold}");
        }

        body.AppendLine();
        body.AppendLine($"Sent from {_site.Value.Name}.");

        var result = await _email.SendAsync(
            EmailMessage.Text(recipient, "Low-stock digest", body.ToString()));
        TempData[result.Succeeded ? "Success" : "Error"] = result.Message;

        return RedirectToAction(nameof(LowStock));
    }

    public async Task<IActionResult> Index(
        string? q,
        int? categoryId = null,
        bool includeInactive = false,
        bool lowStockOnly = false,
        InventorySort sort = InventorySort.Name)
    {
        var model = await _products.SearchAsync(new AdminProductFilter
        {
            Query = q,
            CategoryId = categoryId,
            IncludeInactive = includeInactive,
            LowStockOnly = lowStockOnly,
            Sort = sort
        });

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var model = new ProductFormViewModel
        {
            Categories = await _products.GetCategoriesAsync()
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProductFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.Categories = await _products.GetCategoriesAsync();
            return View(model);
        }

        if (model.ImageFile is not null)
        {
            var upload = await _images.SaveAsync(model.ImageFile);

            if (!upload.Succeeded)
            {
                ModelState.AddModelError(nameof(model.ImageFile), upload.Error!);
                model.Categories = await _products.GetCategoriesAsync();
                return View(model);
            }

            model.ImagePath = upload.Path;
        }

        var result = await _products.CreateAsync(model);

        if (!result.Succeeded)
        {
            model.Categories = await _products.GetCategoriesAsync();

            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            return View(model);
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var model = await _products.GetForEditAsync(id);

        if (model is null)
        {
            TempData["Error"] = "That product could not be found.";
            return RedirectToAction(nameof(Index));
        }

        model.Categories = await _products.GetCategoriesAsync();
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(ProductFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.Categories = await _products.GetCategoriesAsync();
            return View(model);
        }

        if (model.ImageFile is not null)
        {
            var upload = await _images.SaveAsync(model.ImageFile);

            if (!upload.Succeeded)
            {
                ModelState.AddModelError(nameof(model.ImageFile), upload.Error!);
                model.Categories = await _products.GetCategoriesAsync();
                return View(model);
            }

            model.ImagePath = upload.Path;
        }

        var result = await _products.UpdateAsync(model);

        if (!result.Succeeded)
        {
            model.Categories = await _products.GetCategoriesAsync();

            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            return View(model);
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetActive(int id, bool isActive)
    {
        var result = await _products.SetActiveAsync(id, isActive);

        if (result.Succeeded)
        {
            TempData["Success"] = result.Message;
        }
        else
        {
            TempData["Error"] = result.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _products.DeleteAsync(id);

        if (result.Succeeded)
        {
            TempData["Success"] = result.Message;
        }
        else
        {
            TempData["Error"] = result.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Stock(int id)
    {
        var model = await _products.GetStockAsync(id);

        if (model is null)
        {
            TempData["Error"] = "That product could not be found.";
            return RedirectToAction(nameof(Index));
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Stock(StockAdjustmentViewModel model)
    {
        if (!ModelState.IsValid)
        {
            var fresh = await _products.GetStockAsync(model.ProductId);

            if (fresh is null)
            {
                TempData["Error"] = "That product could not be found.";
                return RedirectToAction(nameof(Index));
            }

            model.ProductName = fresh.ProductName;
            model.CurrentStock = fresh.CurrentStock;
            model.History = fresh.History;
            return View(model);
        }

        var before = await _products.GetStockAsync(model.ProductId);

        var result = await _products.AdjustStockAsync(
            model, User.FindFirst(ClaimTypes.NameIdentifier)?.Value);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            var fresh = await _products.GetStockAsync(model.ProductId);

            if (fresh is not null)
            {
                model.ProductName = fresh.ProductName;
                model.CurrentStock = fresh.CurrentStock;
                model.History = fresh.History;
            }

            return View(model);
        }

        if (before is not null && before.CurrentStock == 0)
        {
            var after = await _products.GetStockAsync(model.ProductId);
            var product = await _products.GetForEditAsync(model.ProductId);

            if (after is not null && after.CurrentStock > 0 && product is not null)
            {
                await _stockAlerts.NotifyRestockedAsync(new AquaNepal.Web.Models.Entities.Product
                {
                    Id = model.ProductId,
                    Name = product.Name
                });
            }
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Stock), new { id = model.ProductId });
    }
}
