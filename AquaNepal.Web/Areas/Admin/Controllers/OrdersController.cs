using System.Security.Claims;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Orders;
using AquaNepal.Web.Security;
using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Authorization;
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

    public OrdersController(IOrderService orders)
    {
        _orders = orders;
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
    public async Task<IActionResult> SetStatus(int id, OrderStatus status)
    {
        var result = await _orders.ChangeStatusAsync(
            id, status, User.FindFirst(ClaimTypes.NameIdentifier)?.Value);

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
