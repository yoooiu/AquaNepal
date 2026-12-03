using AquaNepal.Web.Models.ViewModels.Feedback;
using AquaNepal.Web.Security;
using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AquaNepal.Web.Areas.Admin.Controllers;

/// <summary>
/// The feedback queue: read what customers sent from the public page and choose
/// which reviews appear on the home page.
/// </summary>
[Area("Admin")]
[Authorize(Roles = AppRoles.FeedbackManagement)]
public class FeedbackController : Controller
{
    private readonly IFeedbackService _feedback;

    public FeedbackController(IFeedbackService feedback)
    {
        _feedback = feedback;
    }

    public async Task<IActionResult> Index(string? q, bool? published = null, int page = 1)
    {
        var model = await _feedback.SearchAsync(new FeedbackFilter
        {
            Query = q,
            Published = published,
            Page = page < 1 ? 1 : page
        });

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetPublished(int id, bool isPublished)
    {
        var result = await _feedback.SetPublishedAsync(id, isPublished);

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
