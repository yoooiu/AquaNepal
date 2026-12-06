using AquaNepal.Web.Models.ViewModels.Services;
using AquaNepal.Web.Security;
using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AquaNepal.Web.Areas.Admin.Controllers;

/// <summary>
/// The maintenance plans shown on the public Services page. Prices are free text
/// because plans are billed in different rhythms (per month, per visit...), so
/// administrators can change any part of a card without a developer.
/// </summary>
[Area("Admin")]
[Authorize(Roles = AppRoles.ServiceManagement)]
public class MaintenancePlansController : Controller
{
    private readonly IMaintenancePlanService _plans;

    public MaintenancePlansController(IMaintenancePlanService plans)
    {
        _plans = plans;
    }

    public async Task<IActionResult> Index()
    {
        var model = await _plans.GetAllAsync();
        return View(model);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new MaintenancePlanFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(MaintenancePlanFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _plans.CreateAsync(model);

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
        var model = await _plans.GetForEditAsync(id);

        if (model is null)
        {
            TempData["Error"] = "That maintenance plan could not be found.";
            return RedirectToAction(nameof(Index));
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(MaintenancePlanFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _plans.UpdateAsync(model);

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
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _plans.DeleteAsync(id);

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
