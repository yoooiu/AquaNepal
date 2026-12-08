using AquaNepal.Web.Models.ViewModels;
using AquaNepal.Web.Models.ViewModels.Appointments;
using AquaNepal.Web.Models.ViewModels.Feedback;
using AquaNepal.Web.Models.ViewModels.Cart;
using AquaNepal.Web.Models.ViewModels.Content;
using AquaNepal.Web.Models.ViewModels.Orders;
using AquaNepal.Web.Models.ViewModels.Products;
using AquaNepal.Web.Models.ViewModels.Quotes;
using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using AquaNepal.Web.Security;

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
    private readonly IContentService _managedContent;
    private readonly IStockAlertService _stockAlerts;
    private readonly IQuoteService _quotes;
    private readonly INotificationService _notifications;

    public PagesController(
        IPublicContentService content,
        IAppointmentService appointments,
        IMaintenancePlanService maintenancePlans,
        IFeedbackService feedback,
        IProductService products,
        IOrderService orders,
        ICartService cart,
        IContentService managedContent,
        IStockAlertService stockAlerts,
        IQuoteService quotes,
        INotificationService notifications)
    {
        _content = content;
        _appointments = appointments;
        _maintenancePlans = maintenancePlans;
        _feedback = feedback;
        _products = products;
        _orders = orders;
        _cart = cart;
        _managedContent = managedContent;
        _stockAlerts = stockAlerts;
        _quotes = quotes;
        _notifications = notifications;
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

        var reviews = await _managedContent.GetProductReviewsAsync(model.Id);
        model.Reviews = reviews.Reviews;
        model.AverageRating = reviews.AverageRating;
        model.StockAlert.ProductId = model.Id;

        return View(model);
    }

    [HttpPost("products/{slug}/reviews")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("public-forms")]
    [ValidateFormGuard]
    public async Task<IActionResult> Review(string slug, ProductReviewFormViewModel model)
    {
        if (!string.IsNullOrWhiteSpace(model.Website))
        {
            TempData["Success"] = "Thanks — your review is waiting for approval.";
            return RedirectToAction(nameof(Product), "Pages", new { slug }, "reviews");
        }

        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Enter your name, a rating and a short review.";
            return RedirectToAction(nameof(Product), "Pages", new { slug }, "reviews");
        }

        var result = await _managedContent.SubmitReviewAsync(slug, model);

        if (result.Succeeded)
        {
            await _notifications.SendStaffNoticeAsync(
                $"New product review from {model.Name}",
                "New product review waiting",
                new[]
                {
                    $"{model.Name} · {model.Rating} of 5 stars · /products/{slug}",
                    string.Empty,
                    model.Comment,
                    string.Empty,
                    "Approve it in Admin → Content to show it on the product page."
                });
        }

        TempData[result.Succeeded ? "Success" : "Error"] = result.Message;

        return RedirectToAction(nameof(Product), "Pages", new { slug }, "reviews");
    }

    [HttpPost("products/{slug}/stock-alert")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("public-forms")]
    [ValidateFormGuard]
    public async Task<IActionResult> StockAlert(string slug, StockAlertFormViewModel model)
    {
        if (!string.IsNullOrWhiteSpace(model.Website))
        {
            TempData["Success"] = "We will let you know when it is back in stock.";
            return RedirectToAction(nameof(Product), "Pages", new { slug }, "stock-alert");
        }

        model.ProductId = model.ProductId > 0
            ? model.ProductId
            : (await _products.GetShopProductAsync(slug))?.Id ?? 0;

        var result = await _stockAlerts.RequestAsync(model);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Message;

        return RedirectToAction(nameof(Product), "Pages", new { slug }, "stock-alert");
    }

    [HttpPost("products/{slug}/order")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("public-forms")]
    [ValidateFormGuard]
    public async Task<IActionResult> Order(
        string slug,
        [Bind(Prefix = nameof(ProductPageViewModel.Order))] OrderFormViewModel form)
    {
        if (!string.IsNullOrWhiteSpace(form.Website))
        {
            return RedirectToAction(nameof(Products));
        }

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

        await _notifications.SendOrderConfirmationAsync(result.Order!, form.Email);

        return RedirectToAction(nameof(OrderReceived),
            new { reference = result.Order!.ReferenceNumber });
    }

    [HttpGet("track-order")]
    public async Task<IActionResult> TrackOrder(string? reference, string? phoneNumber)
    {
        var model = new TrackOrderViewModel
        {
            Reference = reference?.Trim() ?? string.Empty,
            PhoneNumber = phoneNumber?.Trim() ?? string.Empty
        };

        if (!string.IsNullOrWhiteSpace(model.Reference) &&
            !string.IsNullOrWhiteSpace(model.PhoneNumber))
        {
            model.Searched = true;
            model.Order = await _orders.TrackAsync(model.Reference, model.PhoneNumber);
        }

        return View(model);
    }

    [HttpGet("custom-quote")]
    public IActionResult CustomQuote() => View(new QuoteFormViewModel());

    [HttpPost("custom-quote")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("public-forms")]
    [ValidateFormGuard]
    public async Task<IActionResult> CustomQuote(QuoteFormViewModel model)
    {
        if (!string.IsNullOrWhiteSpace(model.Website))
        {
            TempData["Success"] = "Thanks — we will be in touch about your project.";
            return RedirectToAction(nameof(Contact));
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var confirmation = await _quotes.SubmitAsync(model);

        await _notifications.SendQuoteConfirmationAsync(confirmation, model.Email);

        return RedirectToAction(nameof(QuoteReceived),
            new { reference = confirmation.ReferenceNumber });
    }

    [HttpGet("custom-quote/received/{reference}")]
    public async Task<IActionResult> QuoteReceived(string reference)
    {
        var confirmation = string.IsNullOrWhiteSpace(reference)
            ? null
            : await _quotes.GetConfirmationAsync(reference);

        if (confirmation is null)
        {
            TempData["Error"] = "That quote reference could not be found.";
            return RedirectToAction(nameof(CustomQuote));
        }

        return View(confirmation);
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
    [EnableRateLimiting("public-forms")]
    [ValidateFormGuard]
    public async Task<IActionResult> Checkout(CheckoutViewModel model)
    {
        var cart = await _cart.GetCartAsync();
        if (cart.Items.Count == 0)
        {
            TempData["Error"] = "Your cart is empty.";
            return RedirectToAction(nameof(Cart));
        }

        model.Cart = cart;

        if (!string.IsNullOrWhiteSpace(model.Order.Website))
        {
            return RedirectToAction(nameof(Cart));
        }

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

        await _notifications.SendOrderConfirmationAsync(result.Order!, model.Order.Email);

        return RedirectToAction(nameof(OrderReceived),
            new { reference = result.Order!.ReferenceNumber });
    }

    public async Task<IActionResult> Gallery() => View(await _managedContent.GetGalleryAsync());

    [HttpGet]
    public async Task<IActionResult> BookAppointment(string? service, int? plan)
    {
        // A service card links here with the catalogue slug, and a maintenance
        // plan card adds its plan id so the request records both.
        var model = await _appointments.NewPublicFormAsync(service, plan);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("public-forms")]
    [ValidateFormGuard]
    public async Task<IActionResult> BookAppointment(PublicBookingFormViewModel model)
    {
        if (!string.IsNullOrWhiteSpace(model.Website))
        {
            return RedirectToAction(nameof(BookAppointment));
        }

        if (!ModelState.IsValid)
        {
            var fresh = await _appointments.NewPublicFormAsync(null, model.MaintenancePlanId);
            model.Services = fresh.Services;
            model.MaintenancePlanTitle = fresh.MaintenancePlanTitle;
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
            var fresh = await _appointments.NewPublicFormAsync(null, model.MaintenancePlanId);
            model.Services = fresh.Services;
            model.MaintenancePlanTitle = fresh.MaintenancePlanTitle;
            return View(model);
        }

        await _notifications.SendBookingConfirmationAsync(result.Confirmation!, model.Email);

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
    [EnableRateLimiting("public-forms")]
    [ValidateFormGuard]
    public async Task<IActionResult> Feedback(FeedbackFormViewModel model)
    {
        if (!string.IsNullOrWhiteSpace(model.Website))
        {
            TempData["Success"] = "Thank you — your feedback has been received.";
            return RedirectToAction(nameof(Feedback));
        }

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

        await _notifications.SendStaffNoticeAsync(
            $"New feedback from {model.FullName}",
            "New feedback waiting",
            new[]
            {
                $"{model.FullName} · {model.PhoneNumber} · {model.Rating} of 5 stars",
                string.IsNullOrWhiteSpace(model.Email) ? string.Empty : model.Email!,
                string.Empty,
                model.Message,
                string.Empty,
                "Approve it in Admin → Feedback to show it on the site."
            });

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Feedback));
    }

    /// <summary>
    /// Every approved product review and every published piece of feedback in
    /// one place, so the marketing pages point at a real record of work.
    /// </summary>
    [HttpGet("reviews")]
    public async Task<IActionResult> Reviews()
    {
        var reviews = await _managedContent.GetReviewsForAdminAsync(true);
        var testimonials = await _feedback.GetPublishedTestimonialsAsync(24);

        return View(new ReviewsPageViewModel
        {
            ProductReviews = reviews.Select(review => new PublicReviewViewModel
            {
                Name = review.Name,
                Rating = review.Rating,
                Comment = review.Comment,
                CreatedAt = review.CreatedAt,
                ProductName = review.ProductName,
                ProductSlug = review.ProductSlug
            }).ToList(),
            Testimonials = testimonials
        });
    }

    [HttpGet("manage-booking")]
    public async Task<IActionResult> ManageBooking(string? reference, string? phoneNumber)
    {
        var model = new ManageBookingViewModel
        {
            Reference = reference?.Trim() ?? string.Empty,
            PhoneNumber = phoneNumber?.Trim() ?? string.Empty
        };

        if (!string.IsNullOrWhiteSpace(model.Reference) &&
            !string.IsNullOrWhiteSpace(model.PhoneNumber))
        {
            model.Searched = true;
            model.Booking = await _appointments.GetPublicBookingAsync(
                model.Reference, model.PhoneNumber);
        }

        return View(model);
    }

    [HttpPost("manage-booking/cancel")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelBooking(string reference, string phoneNumber)
    {
        var result = await _appointments.CancelPublicBookingAsync(reference, phoneNumber);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Message;

        return RedirectToAction(nameof(ManageBooking), new { reference, phoneNumber });
    }

    /// <summary>
    /// A calendar file for a scheduled visit, so the customer can add it to
    /// their own calendar without copying the details by hand.
    /// </summary>
    [HttpGet("manage-booking/{reference}.ics")]
    public async Task<IActionResult> BookingCalendar(string reference, string phoneNumber)
    {
        var booking = await _appointments.GetPublicBookingAsync(reference, phoneNumber);

        if (booking is null || booking.AppointmentDate is null || booking.StartTime is null)
        {
            TempData["Error"] = "That booking is not scheduled yet, so there is nothing to add to a calendar.";
            return RedirectToAction(nameof(ManageBooking), new { reference, phoneNumber });
        }

        var start = booking.AppointmentDate.Value.ToDateTime(TimeOnly.FromTimeSpan(booking.StartTime.Value));
        var end = booking.EndTime is { } endTime
            ? booking.AppointmentDate.Value.ToDateTime(TimeOnly.FromTimeSpan(endTime))
            : start.AddHours(1);

        string Stamp(DateTime value) => value.ToString("yyyyMMdd'T'HHmmss");

        var lines = new[]
        {
            "BEGIN:VCALENDAR",
            "VERSION:2.0",
            "PRODID:-//AquariaNepal//Booking//EN",
            "CALSCALE:GREGORIAN",
            "METHOD:PUBLISH",
            "BEGIN:VEVENT",
            $"UID:{booking.ReferenceNumber}@aquanepal.com",
            $"DTSTAMP:{Stamp(DateTime.Now)}Z",
            $"DTSTART:{Stamp(start)}",
            $"DTEND:{Stamp(end)}",
            $"SUMMARY:{booking.ServiceName} — AquariaNepal",
            $"DESCRIPTION:Booking {booking.ReferenceNumber} for {booking.CustomerName}. " +
            "Call +977 9701222668 if anything changes.",
            "LOCATION:AquariaNepal showroom or your address, as agreed",
            "END:VEVENT",
            "END:VCALENDAR"
        };

        var content = string.Join("\r\n", lines) + "\r\n";

        return File(System.Text.Encoding.UTF8.GetBytes(content),
            "text/calendar", $"aquarianepal-{booking.ReferenceNumber}.ics");
    }

    public IActionResult Contact() => View();

    public async Task<IActionResult> Faq() => View(await _managedContent.GetFaqsAsync());
}
