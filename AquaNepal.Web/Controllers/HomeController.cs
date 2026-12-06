using System.Diagnostics;
using AquaNepal.Web.Models;
using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace AquaNepal.Web.Controllers;

public class HomeController : Controller
{
    private readonly IPublicContentService _content;
    private readonly IFeedbackService _feedback;
    private readonly IAppointmentService _appointments;
    private readonly IContentService _managedContent;

    public HomeController(
        IPublicContentService content,
        IFeedbackService feedback,
        IAppointmentService appointments,
        IContentService managedContent)
    {
        _content = content;
        _feedback = feedback;
        _appointments = appointments;
        _managedContent = managedContent;
    }

    public async Task<IActionResult> Index()
    {
        // The featured list is a shortlist of the live catalogue, so a service
        // paused in the back office leaves the home page along with the
        // Services page and the booking dropdown.
        var activeSlugs = await _appointments.GetActiveServiceSlugsAsync();
        var model = _content.GetHomePage(activeSlugs);
        var published = await _feedback.GetPublishedTestimonialsAsync();
        var managed = await _managedContent.GetTestimonialsAsync();

        // Testimonials managed in the admin area take over the section, then
        // approved feedback, with the sample quotes as the final fallback.
        if (managed.Count > 0)
        {
            model.Testimonials = managed;
        }
        else if (published.Count > 0)
        {
            model.Testimonials = published;
        }

        return View(model);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
