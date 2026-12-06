using AquaNepal.Web.Models.ViewModels;
using AquaNepal.Web.Models.ViewModels.Appointments;
using AquaNepal.Web.Models.ViewModels.Feedback;
using AquaNepal.Web.Models.ViewModels.Cart;
using AquaNepal.Web.Models.ViewModels.Products;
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
    private readonly IMaintenancePlanService _maintenancePlans;
    private readonly IFeedbackService _feedback;
    private readonly IProductService _products;
    private readonly IOrderService _orders;
    private readonly ICartService _cart;

    public PagesController(
        IPublicContentService content,
        IAppointmentService appointments,
        IMaintenancePlanService maintenancePlans,
        IFeedbackService feedback,
        IProductService products,
        IOrderService orders,
        ICartService cart)
    {
        _content = content;
        _appointments = appointments;
        _maintenancePlans = maintenancePlans;
        _feedback = feedback;
        _products = products;
        _orders = orders;
        _cart = cart;
    }

    public IActionResult About() => View();

    public async Task<IActionResult> Services()
    {
        var activeSlugs = await _appointments.GetActiveServiceSlugsAsync();

        // A paused service disappears from the public site completely; the Admin
        // catalogue keeps it so it can be edited or reactivated later.
        var services = _content.GetServices()
            .Where(service => activeSlugs.Contains(service.Slug, StringComparer.OrdinalIgnoreCase))
            .ToList();

        return View(new ServicesPageViewModel
        {
            Services = services,
            MaintenancePlans = await _maintenancePlans.GetAllAsync()
        });
    }

    // The shop is the customer-facing part of the site, so it gets short, linkable
    // URLs of its own instead of /Pages/Products?slug=... .
    [HttpGet("products")]
    public async Task<IActionResult> Products(string? category, string? q) =>
        View(await _products.GetShopAsync(category, q));

    [HttpGet("products/{slug}")]
    public async Task<IActionResult> Product(string slug)
    {
        var model = await _products.GetShopProductAsync(slug);

        if (model is null)
        {
            TempData["Error"] = "That product could not be found.";
            return RedirectToAction(nameof(Products));
        }

        return View(model);
    }

    [HttpPost("products/{slug}/order")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Order(
        string slug,
        [Bind(Prefix = nameof(ProductPageViewModel.Order))] OrderFormViewModel form)
    {
        if (!ModelState.IsValid)
        {
            return await RedisplayProductAsync(slug, form);
        }

        var result = await _orders.PlaceOrderAsync(slug, form);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            return await RedisplayProductAsync(slug, form);
        }

        return RedirectToAction(nameof(OrderReceived),
            new { reference = result.Order!.ReferenceNumber });
    }

    [HttpGet("orders/{reference}")]
    public async Task<IActionResult> OrderReceived(string reference)
    {
        var order = string.IsNullOrWhiteSpace(reference)
            ? null
            : await _orders.GetReceivedAsync(reference);

        if (order is null)
        {
            TempData["Error"] = "That order reference could not be found.";
            return RedirectToAction(nameof(Products));
        }

        return View(order);
    }

    private async Task<IActionResult> RedisplayProductAsync(string slug, OrderFormViewModel form)
    {
        var page = await _products.GetShopProductAsync(slug, form);

        if (page is null)
        {
            TempData["Error"] = "That product is no longer available.";
            return RedirectToAction(nameof(Products));
        }

        return View("Product", page);
    }

    [HttpGet("cart")]
    public async Task<IActionResult> Cart()
    {
        var model = await _cart.GetCartAsync();
        return View(model);
    }

    [HttpPost("cart/add/{slug}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddToCart(string slug, int quantity = 1)
    {
        var product = await _products.GetShopProductAsync(slug);
        if (product is null)
        {
            TempData["Error"] = "That product could not be found.";
            return RedirectToAction(nameof(Products));
        }

        var result = await _cart.AddAsync(product.Id, Math.Max(1, quantity));

        if (result.Succeeded)
        {
            TempData["Success"] = result.Message;
        }
        else
        {
            TempData["Error"] = string.Join(" ", result.Errors);
        }

        return RedirectToAction(nameof(Cart));
    }

    [HttpPost("cart/update")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateCart(int productId, int quantity)
    {
        var result = await _cart.UpdateAsync(productId, quantity);

        if (result.Succeeded)
        {
            TempData["Success"] = result.Message;
        }
        else
        {
            TempData["Error"] = string.Join(" ", result.Errors);
        }

        return RedirectToAction(nameof(Cart));
    }

    [HttpPost("cart/remove/{productId}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveFromCart(int productId)
    {
        await _cart.RemoveAsync(productId);
        TempData["Success"] = "Item removed from your cart.";
        return RedirectToAction(nameof(Cart));
    }

    [HttpGet("checkout")]
    public async Task<IActionResult> Checkout()
    {
        var cart = await _cart.GetCartAsync();
        if (cart.Items.Count == 0)
        {
            TempData["Error"] = "Your cart is empty.";
            return RedirectToAction(nameof(Cart));
        }

        return View(new CheckoutViewModel { Cart = cart });
    }

    [HttpPost("checkout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Checkout(CheckoutViewModel model)
    {
        var cart = await _cart.GetCartAsync();
        if (cart.Items.Count == 0)
        {
            TempData["Error"] = "Your cart is empty.";
            return RedirectToAction(nameof(Cart));
        }

        model.Cart = cart;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var lines = await _cart.GetLinesAsync();
        var result = await _orders.PlaceOrderFromCartAsync(model.Order, lines);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            return View(model);
        }

        await _cart.ClearAsync();
        return RedirectToAction(nameof(OrderReceived),
            new { reference = result.Order!.ReferenceNumber });
    }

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
