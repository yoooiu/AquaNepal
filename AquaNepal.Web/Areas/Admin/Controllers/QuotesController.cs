using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Quotes;
using AquaNepal.Web.Security;
using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AquaNepal.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = AppRoles.ServiceManagement)]
public class QuotesController : Controller
{
    private readonly IQuoteService _quotes;

    public QuotesController(IQuoteService quotes)
    {
        _quotes = quotes;
    }

    public async Task<IActionResult> Index(string? q, QuoteStatus? status)
    {
        var model = await _quotes.SearchAsync(new QuoteFilter { Query = q, Status = status });
        return View(model);
    }

    public async Task<IActionResult> Details(int id)
    {
        var model = await _quotes.GetDetailsAsync(id);

        if (model is null)
        {
            TempData["Error"] = "That quote request could not be found.";
            return RedirectToAction(nameof(Index));
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(QuoteDetailsViewModel model)
    {
        var result = await _quotes.UpdateAsync(model);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Message;

        return RedirectToAction(nameof(Details), new { id = model.Quote.Id });
    }
}
