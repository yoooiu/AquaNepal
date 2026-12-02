using AquaNepal.Web.Models.ViewModels.Services;
using AquaNepal.Web.Security;
using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AquaNepal.Web.Areas.Admin.Controllers;

/// <summary>
/// The service catalogue: what the business offers, how long a visit takes and
/// what it costs. Prices are management decisions, so this module is restricted
/// to administrators and managers.
/// </summary>
[Area("Admin")]
[Authorize(Roles = AppRoles.ServiceManagement)]
public class ServicesController : Controller
{
    private readonly IServiceCatalogueService _services;

    public ServicesController(IServiceCatalogueService services)
    {
        _services = services;
    }

    public async Task<IActionResult> Index(string? q, bool includeInactive = false)
    {
        var model = await _services.SearchAsync(q, includeInactive);
        return View(model);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new ServiceFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ServiceFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _services.CreateAsync(model);

        if (!result.Succeeded)
        {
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
        var model = await _services.GetForEditAsync(id);

        if (model is null)
        {
            TempData["Error"] = "That service could not be found.";
            return RedirectToAction(nameof(Index));
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(ServiceFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _services.UpdateAsync(model);

        if (!result.Succeeded)
        {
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
        var result = await _services.SetActiveAsync(id, isActive);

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
}
