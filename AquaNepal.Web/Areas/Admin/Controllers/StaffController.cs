using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Staff;
using AquaNepal.Web.Security;
using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace AquaNepal.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = AppRoles.Admin)]
public class StaffController : Controller
{
    private readonly IStaffService _staff;
    private readonly UserManager<ApplicationUser> _userManager;

    public StaffController(IStaffService staff, UserManager<ApplicationUser> userManager)
    {
        _staff = staff;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        var staff = await _staff.GetAllAsync();
        ViewBag.CurrentUserId = _userManager.GetUserId(User);
        return View(staff);
    }

    [HttpGet]
    public IActionResult Create()
    {
        PopulateRoles();
        return View(new CreateStaffViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateStaffViewModel model)
    {
        if (!ModelState.IsValid)
        {
            PopulateRoles(model.Role);
            return View(model);
        }

        var result = await _staff.CreateAsync(model);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            PopulateRoles(model.Role);
            return View(model);
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string id)
    {
        var staff = await _staff.GetByIdAsync(id);

        if (staff is null)
        {
            TempData["Error"] = "That staff account could not be found.";
            return RedirectToAction(nameof(Index));
        }

        PopulateRoles(staff.Role);

        return View(new EditStaffViewModel
        {
            Id = staff.Id,
            FullName = staff.FullName,
            Email = staff.Email,
            PhoneNumber = staff.PhoneNumber,
            Role = staff.Role,
            IsActive = staff.IsActive
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(EditStaffViewModel model)
    {
        if (!ModelState.IsValid)
        {
            PopulateRoles(model.Role);
            return View(model);
        }

        var currentUserId = _userManager.GetUserId(User);

        if (model.Id == currentUserId && !model.IsActive)
        {
            ModelState.AddModelError(nameof(model.IsActive), "You cannot deactivate your own account.");
            PopulateRoles(model.Role);
            return View(model);
        }

        var result = await _staff.UpdateAsync(model);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            PopulateRoles(model.Role);
            return View(model);
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetActive(string id, bool isActive)
    {
        if (id == _userManager.GetUserId(User))
        {
            TempData["Error"] = "You cannot deactivate your own account.";
            return RedirectToAction(nameof(Index));
        }

        var result = await _staff.SetActiveAsync(id, isActive);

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

    private void PopulateRoles(string? selected = null)
    {
        ViewBag.Roles = AppRoles.All
            .Select(role => new SelectListItem(role, role, role == selected))
            .ToList();
    }
}
