using System.Diagnostics;
using AquaNepal.Web.Models;
using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace AquaNepal.Web.Controllers;

public class HomeController : Controller
{
    private readonly IPublicContentService _content;

    public HomeController(IPublicContentService content)
    {
        _content = content;
    }

    public IActionResult Index()
    {
        return View(_content.GetHomePage());
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
