using AquaNepal.Web.Security;
using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AquaNepal.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = AppRoles.FeedbackManagement)]
public class ReviewsController : Controller
{
    private readonly IContentService _content;

    public ReviewsController(IContentService content)
    {
        _content = content;
    }

    public async Task<IActionResult> Index(bool? approved = null)
    {
        ViewData["Approved"] = approved;
        return View(await _content.GetReviewsForAdminAsync(approved));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetApproved(int id, bool isApproved)
    {
        var result = await _content.SetReviewApprovedAsync(id, isApproved);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Message;

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _content.DeleteReviewAsync(id);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Message;

        return RedirectToAction(nameof(Index));
    }
}
