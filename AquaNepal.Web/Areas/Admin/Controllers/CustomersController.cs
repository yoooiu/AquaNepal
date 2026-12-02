using AquaNepal.Web.Models.ViewModels.Customers;
using AquaNepal.Web.Security;
using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AquaNepal.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = AppRoles.CustomerManagement)]
public class CustomersController : Controller
{
    private readonly ICustomerService _customers;

    public CustomersController(ICustomerService customers)
    {
        _customers = customers;
    }

    public async Task<IActionResult> Index(string? q, int page = 1)
    {
        var model = await _customers.SearchAsync(q, page);
        return View(model);
    }

    public async Task<IActionResult> Details(int id)
    {
        var customer = await _customers.GetProfileAsync(id);

        if (customer is null)
        {
            TempData["Error"] = "That customer could not be found.";
            return RedirectToAction(nameof(Index));
        }

        return View(customer);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new CustomerFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CustomerFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _customers.CreateAsync(model);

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
        var model = await _customers.GetForEditAsync(id);

        if (model is null)
        {
            TempData["Error"] = "That customer could not be found.";
            return RedirectToAction(nameof(Index));
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(CustomerFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _customers.UpdateAsync(model);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            return View(model);
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Details), new { id = model.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetActive(int id, bool isActive)
    {
        var result = await _customers.SetActiveAsync(id, isActive);

        if (result.Succeeded)
        {
            TempData["Success"] = result.Message;
        }
        else
        {
            TempData["Error"] = result.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }
}
