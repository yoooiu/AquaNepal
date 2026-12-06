using AquaNepal.Web.Security;
using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AquaNepal.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = AppRoles.ProductManagement)]
public class StockAlertsController : Controller
{
    private readonly IStockAlertService _alerts;

    public StockAlertsController(IStockAlertService alerts)
    {
        _alerts = alerts;
    }

    public async Task<IActionResult> Index() => View(await _alerts.GetForAdminAsync());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _alerts.DeleteAsync(id);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Message;

        return RedirectToAction(nameof(Index));
    }
}
