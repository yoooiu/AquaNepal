using System.Diagnostics;
using AquaNepal.Web.Models;
using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace AquaNepal.Web.Controllers;

public class HomeController : Controller
{
    private readonly IPublicContentService _content;
    private readonly IFeedbackService _feedback;

    public HomeController(IPublicContentService content, IFeedbackService feedback)
    {
        _content = content;
        _feedback = feedback;
    }

    public async Task<IActionResult> Index()
    {
        var model = _content.GetHomePage();
        var published = await _feedback.GetPublishedTestimonialsAsync();

        // Reviews approved in the back office take over the section; the sample
        // quotes stay only until the first one is published.
        if (published.Count > 0)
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
