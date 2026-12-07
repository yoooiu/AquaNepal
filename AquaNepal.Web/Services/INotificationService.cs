using AquaNepal.Web.Models;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Appointments;
using AquaNepal.Web.Models.ViewModels.Products;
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
}

public class NotificationService : INotificationService
{
    private readonly IEmailSender _email;
    private readonly SiteInfo _site;
    private readonly EmailSettings _emailSettings;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        IEmailSender email,
        IOptions<SiteInfo> site,
        IOptions<EmailSettings> emailSettings,
        ILogger<NotificationService> logger)
    {
        _email = email;
        _site = site.Value;
        _emailSettings = emailSettings.Value;
        _logger = logger;
    }

    private string AdminAddress => string.IsNullOrWhiteSpace(_emailSettings.AdminAddress)
        ? _site.Email
        : _emailSettings.AdminAddress!;

    public async Task SendOrderConfirmationAsync(OrderReceivedViewModel order, string? customerEmail)
    {
        var body = string.Join("\n", new[]
        {
            $"Hello {order.CustomerName},",
            string.Empty,
            "Thank you for your order request. Here is what we have:",
            string.Empty,
            $"Reference: {order.ReferenceNumber}",
            $"Product:   {order.ProductName}",
            $"Quantity:  {order.Quantity}",
            $"Items:     NPR {order.Subtotal:N0}",
            order.DeliveryFee > 0 ? $"Delivery:  NPR {order.DeliveryFee:N0}" : null,
            $"Total:     NPR {order.Total:N0}",
            $"Fulfilment: {FulfilmentRules.Label(order.Fulfilment)}",
            $"Payment:    {PaymentMethodRules.Label(order.PaymentMethod)} (pay on handover)",
            string.IsNullOrWhiteSpace(order.Address) ? null : $"Address:    {order.Address}",
            string.Empty,
            "Our team will call you to confirm stock and the pickup or delivery slot.",
            "Nothing has been charged online.",
            string.Empty,
            $"Keep this reference to track the order: {order.ReferenceNumber}",
            $"Questions? Call {_site.Mobile} or message us on WhatsApp.",
            string.Empty,
            _site.Name
        }.Where(line => line is not null));

        await DeliverAsync(
            customerEmail,
            $"Order {order.ReferenceNumber} received — {_site.Name}",
            body,
            $"New order {order.ReferenceNumber} from {order.CustomerName} ({order.ProductName})");
    }

    public async Task SendBookingConfirmationAsync(BookingConfirmationViewModel booking, string? customerEmail)
    {
        var body = string.Join("\n", new[]
        {
            $"Hello {booking.CustomerName},",
            string.Empty,
            "Thank you for booking with us. Here is what we have:",
            string.Empty,
            $"Reference: {booking.ReferenceNumber}",
            $"Service:   {booking.ServiceName}",
            string.IsNullOrWhiteSpace(booking.MaintenancePlanTitle)
                ? null
                : $"Plan:      {booking.MaintenancePlanTitle}",
            $"From:      NPR {booking.EstimatedCost:N0} (final quote agreed before work starts)",
            string.Empty,
            "We will call you to agree the date and the technician. No payment is taken online.",
            string.Empty,
            $"Questions? Call {_site.Mobile} or message us on WhatsApp.",
            string.Empty,
            _site.Name
        }.Where(line => line is not null));

        await DeliverAsync(
            customerEmail,
            $"Booking {booking.ReferenceNumber} received — {_site.Name}",
            body,
            $"New booking {booking.ReferenceNumber} from {booking.CustomerName} ({booking.ServiceName})");
    }

    private async Task DeliverAsync(string? customerEmail, string subject, string body, string adminSubject)
    {
        if (!string.IsNullOrWhiteSpace(customerEmail))
        {
            var sent = await _email.SendAsync(customerEmail, subject, body);

            if (!sent.Succeeded)
            {
                _logger.LogInformation(
                    "Confirmation '{Subject}' to {Email} was not sent: {Reason}",
                    subject, customerEmail, sent.Message);
            }
        }

        if (!string.IsNullOrWhiteSpace(AdminAddress))
        {
            var copied = await _email.SendAsync(AdminAddress, adminSubject, body);

            if (!copied.Succeeded)
            {
                _logger.LogInformation(
                    "Admin copy '{Subject}' to {Email} was not sent: {Reason}",
                    adminSubject, AdminAddress, copied.Message);
            }
        }
    }
}
