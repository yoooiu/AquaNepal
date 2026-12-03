using AquaNepal.Web.Models.ViewModels.Appointments;
using AquaNepal.Web.Models.ViewModels.Feedback;
using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace AquaNepal.Web.Controllers;

/// <summary>
/// The public informational pages. Each action is kept thin: content comes
/// from the content service and the view only renders it.
/// </summary>
public class PagesController : Controller
{
    private readonly IPublicContentService _content;
    private readonly IAppointmentService _appointments;
    private readonly IFeedbackService _feedback;

    public PagesController(
        IPublicContentService content,
        IAppointmentService appointments,
        IFeedbackService feedback)
    {
        _content = content;
        _appointments = appointments;
        _feedback = feedback;
    }

    public IActionResult About() => View();

    public IActionResult Services() => View(_content.GetServices());

    public IActionResult Products() => View(_content.GetProductCategories());

    public IActionResult Gallery() => View(_content.GetGallery());

    [HttpGet]
    public async Task<IActionResult> BookAppointment(string? service)
    {
        // A service card links here with the catalogue slug, so the form opens
        // with that service already selected.
        var model = await _appointments.NewPublicFormAsync(service);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BookAppointment(PublicBookingFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.Services = (await _appointments.NewPublicFormAsync()).Services;
            return View(model);
        }

        var result = await _appointments.CreatePublicBookingAsync(model);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            // The submitted form only carried the chosen id, so the options are rebuilt.
            model.Services = (await _appointments.NewPublicFormAsync()).Services;
            return View(model);
        }

        return RedirectToAction(nameof(BookingReceived),
            new { reference = result.Confirmation!.ReferenceNumber });
    }

    [HttpGet]
    public async Task<IActionResult> BookingReceived(string reference)
    {
        var confirmation = string.IsNullOrWhiteSpace(reference)
            ? null
            : await _appointments.GetConfirmationAsync(reference);

        if (confirmation is null)
        {
            TempData["Error"] = "That booking reference could not be found.";
            return RedirectToAction(nameof(BookAppointment));
        }

        return View(confirmation);
    }

    [HttpGet]
    public IActionResult Feedback() => View(new FeedbackFormViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Feedback(FeedbackFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _feedback.SubmitAsync(model);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            return View(model);
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Feedback));
    }

    public IActionResult Contact() => View();

    public IActionResult Faq() => View(_content.GetFaqs());
}
