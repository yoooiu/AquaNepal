using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Appointments;
using AquaNepal.Web.Security;
using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AquaNepal.Web.Areas.Admin.Controllers;

/// <summary>
/// Booking screen for the back office: list and filter appointments, book a
/// visit, assign a technician and move a booking through its statuses.
/// </summary>
[Area("Admin")]
[Authorize(Roles = AppRoles.AppointmentManagement)]
public class AppointmentsController : Controller
{
    private readonly IAppointmentService _appointments;

    public AppointmentsController(IAppointmentService appointments)
    {
        _appointments = appointments;
    }

    public async Task<IActionResult> Index(
        string? q,
        AppointmentStatus? status = null,
        string? scope = "upcoming",
        int page = 1)
    {
        var model = await _appointments.SearchAsync(new AppointmentFilter
        {
            Query = q,
            Status = status,
            Scope = string.IsNullOrWhiteSpace(scope) ? "upcoming" : scope,
            Page = page
        });

        return View(model);
    }

    public async Task<IActionResult> Details(int id)
    {
        var appointment = await _appointments.GetDetailsAsync(id);

        if (appointment is null)
        {
            TempData["Error"] = "That appointment could not be found.";
            return RedirectToAction(nameof(Index));
        }

        return View(appointment);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? customerId = null)
    {
        var model = await _appointments.NewFormAsync();

        if (customerId is not null)
        {
            model.CustomerId = customerId;
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AppointmentFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await RefillOptionsAsync(model);
            return View(model);
        }

        var result = await _appointments.CreateAsync(model);

        if (!result.Succeeded)
        {
            await RefillOptionsAsync(model);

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
        var model = await _appointments.GetForEditAsync(id);

        if (model is null)
        {
            TempData["Error"] = "That appointment could not be found.";
            return RedirectToAction(nameof(Index));
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(AppointmentFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await RefillOptionsAsync(model);
            return View(model);
        }

        var result = await _appointments.UpdateAsync(model);

        if (!result.Succeeded)
        {
            await RefillOptionsAsync(model);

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
    public async Task<IActionResult> SetStatus(int id, AppointmentStatus status)
    {
        var result = await _appointments.ChangeStatusAsync(id, status);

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

    /// <summary>
    /// A rejected post is rendered again, so the dropdowns must be rebuilt: the
    /// view model that came back from the browser only contains the chosen ids.
    /// </summary>
    private async Task RefillOptionsAsync(AppointmentFormViewModel model)
    {
        var fresh = await _appointments.NewFormAsync();
        model.Customers = fresh.Customers;
        model.Services = fresh.Services;
        model.Technicians = fresh.Technicians;
    }
}
