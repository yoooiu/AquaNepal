using System.Security.Claims;
using AquaNepal.Web.Models.ViewModels.Products;
using AquaNepal.Web.Security;
using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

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

    public InventoryController(IProductService products, IProductImageStorage images)
    {
        _products = products;
        _images = images;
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

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Stock), new { id = model.ProductId });
    }
}
