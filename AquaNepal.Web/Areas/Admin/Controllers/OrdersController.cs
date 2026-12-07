using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Orders;
using AquaNepal.Web.Security;
using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace AquaNepal.Web.Areas.Admin.Controllers;

/// <summary>
/// The order queue. Confirming an order takes its units out of stock; cancelling
/// a confirmed order puts them back.
/// </summary>
[Area("Admin")]
[Authorize(Roles = AppRoles.OrderManagement)]
public class OrdersController : Controller
{
    private readonly IOrderService _orders;
    private readonly UserManager<ApplicationUser> _users;

    public OrdersController(IOrderService orders, UserManager<ApplicationUser> users)
    {
        _orders = orders;
        _users = users;
    }

    public async Task<IActionResult> Index(
        string? q,
        string? scope = "open",
        int page = 1)
    {
        var model = await _orders.SearchAsync(new OrderFilter
        {
            Query = q,
            Scope = string.IsNullOrWhiteSpace(scope) ? "open" : scope,
            Page = page
        });

        return View(model);
    }

    public async Task<IActionResult> Details(int id)
    {
        var model = await _orders.GetDetailsAsync(id);

        if (model is null)
        {
            TempData["Error"] = "That order could not be found.";
            return RedirectToAction(nameof(Index));
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetPaid(int id, bool isPaid)
    {
        var result = await _orders.SetPaidAsync(id, isPaid);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Message;

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetStatus(int id, OrderStatus status, string? note)
    {
        var user = await _users.GetUserAsync(User);

        var result = await _orders.ChangeStatusAsync(
            id, status, user?.Id, note, user?.FullName);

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
