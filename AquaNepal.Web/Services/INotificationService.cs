using AquaNepal.Web.Models;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Appointments;
using AquaNepal.Web.Models.ViewModels.Products;
using AquaNepal.Web.Models.ViewModels.Quotes;
using Microsoft.Extensions.Options;

namespace AquaNepal.Web.Services;

/// <summary>
/// Customer-facing confirmations. Sending is best effort: an order or booking
/// is never rejected because the mail server is missing or unreachable, and a
/// copy of every confirmation goes to the business address so nothing is lost.
/// </summary>
public interface INotificationService
{
    Task SendOrderConfirmationAsync(OrderReceivedViewModel order, string? customerEmail);

    Task SendBookingConfirmationAsync(BookingConfirmationViewModel booking, string? customerEmail);

    Task SendQuoteConfirmationAsync(QuoteConfirmationViewModel quote, string? customerEmail);

    /// <summary>A short note to the business only, such as "a review is waiting".</summary>
    Task SendStaffNoticeAsync(string subject, string heading, IEnumerable<string?> lines);
}

public class NotificationService : INotificationService
{
    private readonly IEmailQueue _queue;
    private readonly SiteInfo _site;
    private readonly EmailSettings _emailSettings;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        IEmailQueue queue,
        IOptions<SiteInfo> site,
        IOptions<EmailSettings> emailSettings,
        ILogger<NotificationService> logger)
    {
        _queue = queue;
        _site = site.Value;
        _emailSettings = emailSettings.Value;
        _logger = logger;
    }

    private string AdminAddress => string.IsNullOrWhiteSpace(_emailSettings.AdminAddress)
        ? _site.Email
        : _emailSettings.AdminAddress!;

    public Task SendOrderConfirmationAsync(OrderReceivedViewModel order, string? customerEmail)
    {
        var lines = new[]
        {
            $"Hello {order.CustomerName},",
            string.Empty,
            "Thank you for your order. Here is what we have:",
            string.Empty,
            $"Reference: {order.ReferenceNumber}",
            $"Product: {order.ProductName}",
            $"Quantity: {order.Quantity}",
            $"Items: NPR {order.Subtotal:N0}",
            order.DeliveryFee > 0 ? $"Delivery: NPR {order.DeliveryFee:N0}" : null,
            $"Total: NPR {order.Total:N0}",
            $"Fulfilment: {FulfilmentRules.Label(order.Fulfilment)}",
            $"Payment: {PaymentMethodRules.Label(order.PaymentMethod)}",
            string.IsNullOrWhiteSpace(order.Address) ? null : $"Address: {order.Address}",
            string.Empty,
            "Our team will call you to confirm stock and the pickup or delivery slot.",
            "Nothing has been charged online. Pay when the order arrives or when you collect it.",
            string.Empty,
            $"Keep this reference to track the order: {order.ReferenceNumber}"
        };

        Deliver(
            customerEmail,
            $"Order {order.ReferenceNumber} received — {_site.Name}",
            $"Order {order.ReferenceNumber} received",
            lines,
            $"New order {order.ReferenceNumber} from {order.CustomerName} ({order.ProductName})",
            lines);

        return Task.CompletedTask;
    }

    public Task SendBookingConfirmationAsync(BookingConfirmationViewModel booking, string? customerEmail)
    {
        var lines = new[]
        {
            $"Hello {booking.CustomerName},",
            string.Empty,
            "Thank you for booking with us. Here is what we have:",
            string.Empty,
            $"Reference: {booking.ReferenceNumber}",
            $"Service: {booking.ServiceName}",
            string.IsNullOrWhiteSpace(booking.MaintenancePlanTitle)
                ? null
                : $"Plan: {booking.MaintenancePlanTitle}",
            $"From: NPR {booking.EstimatedCost:N0} (final quote agreed before work starts)",
            string.Empty,
            "We will call you to agree the date and the technician. No payment is taken online."
        };

        Deliver(
            customerEmail,
            $"Booking {booking.ReferenceNumber} received — {_site.Name}",
            $"Booking {booking.ReferenceNumber} received",
            lines,
            $"New booking {booking.ReferenceNumber} from {booking.CustomerName} ({booking.ServiceName})",
            lines);

        return Task.CompletedTask;
    }

    public Task SendQuoteConfirmationAsync(QuoteConfirmationViewModel quote, string? customerEmail)
    {
        var lines = new[]
        {
            $"Hello {quote.FullName},",
            string.Empty,
            "Thank you for telling us about your project. Here is what we have:",
            string.Empty,
            $"Reference: {quote.ReferenceNumber}",
            $"City: {quote.City}",
            $"Site visit: {(quote.SiteVisit ? "requested" : "not requested yet")}",
            string.Empty,
            "We will call you to talk through the space, agree a visit, and send a written quote.",
            "No payment is taken at this stage."
        };

        Deliver(
            customerEmail,
            $"Quote request {quote.ReferenceNumber} received — {_site.Name}",
            $"Quote request {quote.ReferenceNumber} received",
            lines,
            $"New quote request {quote.ReferenceNumber} from {quote.FullName} ({quote.City})",
            lines);

        return Task.CompletedTask;
    }

    public Task SendStaffNoticeAsync(string subject, string heading, IEnumerable<string?> lines)
    {
        if (string.IsNullOrWhiteSpace(AdminAddress))
        {
            return Task.CompletedTask;
        }

        _logger.LogInformation("Queued staff notice '{Subject}' for {Email}.", subject, AdminAddress);
        _queue.Enqueue(EmailTemplates.Build(_site, AdminAddress, subject, heading, lines));

        return Task.CompletedTask;
    }

    private void Deliver(
        string? customerEmail,
        string customerSubject,
        string customerHeading,
        IEnumerable<string?> customerLines,
        string adminSubject,
        IEnumerable<string?> adminLines)
    {
        if (!string.IsNullOrWhiteSpace(customerEmail))
        {
            _logger.LogInformation("Queued confirmation '{Subject}' for {Email}.", customerSubject, customerEmail);
            _queue.Enqueue(EmailTemplates.Build(_site, customerEmail, customerSubject, customerHeading, customerLines));
        }

        if (string.IsNullOrWhiteSpace(AdminAddress))
        {
            return;
        }

        _queue.Enqueue(EmailTemplates.Build(_site, AdminAddress, adminSubject, customerHeading, adminLines));
    }
}
