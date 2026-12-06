using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Content;
using AquaNepal.Web.Security;
using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AquaNepal.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = AppRoles.ServiceManagement)]
public class ContentController : Controller
{
    private readonly IContentService _content;

    public ContentController(IContentService content)
    {
        _content = content;
    }

    public async Task<IActionResult> Index(ContentKind kind = ContentKind.Gallery)
    {
        ViewData["Kind"] = kind;
        return View(new ContentKindPageViewModel
        {
            Kind = kind,
            Entries = await _content.GetForAdminAsync(kind)
        });
    }

    [HttpGet]
    public async Task<IActionResult> Create(ContentKind kind = ContentKind.Gallery) =>
        View("Create", await _content.NewFormAsync(kind));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ContentEntryFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View("Create", model);
        }

        var result = await _content.CreateAsync(model);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            return View("Create", model);
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Index), new { kind = model.Kind });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, ContentKind kind = ContentKind.Gallery)
    {
        var model = await _content.GetForEditAsync(kind, id);

        if (model is null)
        {
            TempData["Error"] = "That entry could not be found.";
            return RedirectToAction(nameof(Index), new { kind });
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(ContentEntryFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _content.UpdateAsync(model);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            return View(model);
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Index), new { kind = model.Kind });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, ContentKind kind)
    {
        var result = await _content.DeleteAsync(kind, id);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Message;

        return RedirectToAction(nameof(Index), new { kind });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetPublished(int id, ContentKind kind, bool isPublished)
    {
        var result = await _content.SetPublishedAsync(kind, id, isPublished);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Message;

        return RedirectToAction(nameof(Index), new { kind });
    }
}
