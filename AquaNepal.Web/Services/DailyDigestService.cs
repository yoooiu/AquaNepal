using AquaNepal.Web.Data;
using AquaNepal.Web.Models;
using AquaNepal.Web.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AquaNepal.Web.Services;

/// <summary>
/// The morning summary a small shop actually reads: who is coming today, what is
/// waiting for a call, and what is about to run out. It is deliberately one
/// email rather than a stream of alerts, so it stays useful.
/// </summary>
public interface IDailyDigestService
{
    Task SendAsync(CancellationToken cancellationToken = default);
}

public class DailyDigestService : IDailyDigestService
{
    private readonly ApplicationDbContext _db;
    private readonly INotificationService _notifications;
    private readonly DigestSettings _settings;
    private readonly SiteInfo _site;
    private readonly ILogger<DailyDigestService> _logger;

    public DailyDigestService(
        ApplicationDbContext db,
        INotificationService notifications,
        IOptions<DigestSettings> settings,
        IOptions<SiteInfo> site,
        ILogger<DailyDigestService> logger)
    {
        _db = db;
        _notifications = notifications;
        _settings = settings.Value;
        _site = site.Value;
        _logger = logger;
    }

    public async Task SendAsync(CancellationToken cancellationToken = default)
    {
        var now = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, DigestClock.Resolve(_settings.TimeZoneId));
        var today = DateOnly.FromDateTime(now.DateTime);

        var visits = await _db.Appointments
            .AsNoTracking()
            .Include(appointment => appointment.Customer)
            .Include(appointment => appointment.Service)
            .Where(appointment => appointment.AppointmentDate == today &&
                                  appointment.Status == AppointmentStatus.Confirmed)
            .ToListAsync(cancellationToken);

        // Sorted here rather than in the query: SQLite (which the tests use)
        // cannot ORDER BY a TimeSpan column, and a day's visits are few.
        visits = visits
            .OrderBy(appointment => appointment.StartTime ?? TimeSpan.MaxValue)
            .ToList();

        var pendingBookings = await _db.Appointments
            .CountAsync(appointment => appointment.Status == AppointmentStatus.Pending, cancellationToken);

        var pendingOrders = await _db.Orders
            .AsNoTracking()
            .Include(order => order.Customer)
            .Where(order => order.Status == OrderStatus.Pending)
            .OrderByDescending(order => order.CreatedAt)
            .Take(10)
            .ToListAsync(cancellationToken);

        var newQuotes = await _db.QuoteRequests
            .CountAsync(quote => quote.Status == QuoteStatus.New, cancellationToken);

        var unapprovedFeedback = await _db.Feedback
            .CountAsync(feedback => !feedback.IsPublished, cancellationToken);

        var unapprovedReviews = await _db.ProductReviews
            .CountAsync(review => !review.IsApproved, cancellationToken);

        var lowStock = await _db.Products
            .AsNoTracking()
            .Where(product => product.IsActive && product.StockQuantity <= product.LowStockThreshold)
            .OrderBy(product => product.StockQuantity)
            .Take(10)
            .ToListAsync(cancellationToken);

        var lines = new List<string>
        {
            $"Good morning. Here is where {_site.Name} stands on {today:ddd d MMM yyyy}.",
            string.Empty,
            $"Visits booked today: {visits.Count}"
        };

        if (visits.Count == 0)
        {
            lines.Add("  (nothing on the calendar)");
        }

        foreach (var visit in visits)
        {
            var start = visit.StartTime is null ? "time TBC" : visit.StartTime.Value.ToString(@"hh\:mm");
            lines.Add($"  {start} · {visit.Customer?.FullName ?? "Customer"} · {visit.Service?.Name ?? "Service"} · {visit.ReferenceNumber}");
        }

        lines.Add(string.Empty);
        lines.Add($"Bookings waiting to be confirmed: {pendingBookings}");
        lines.Add($"Orders waiting to be confirmed: {pendingOrders.Count}");

        foreach (var order in pendingOrders)
        {
            lines.Add($"  {order.ReferenceNumber} · {order.Customer?.FullName ?? "Customer"} · NPR {order.Total:N0}");
        }

        lines.Add($"New quote requests: {newQuotes}");
        lines.Add($"Feedback awaiting approval: {unapprovedFeedback}");
        lines.Add($"Product reviews awaiting approval: {unapprovedReviews}");

        lines.Add(string.Empty);
        lines.Add(lowStock.Count == 0
            ? "Stock: nothing at or below its low-stock threshold."
            : $"Stock at or below its threshold: {lowStock.Count}");

        foreach (var product in lowStock)
        {
            lines.Add($"  {product.Name} · {product.StockQuantity} left (threshold {product.LowStockThreshold})");
        }

        lines.Add(string.Empty);
        lines.Add("Open the admin area to action any of this.");

        await _notifications.SendStaffNoticeAsync(
            $"Daily digest — {today:ddd d MMM}",
            "Today's shop summary",
            lines);

        _logger.LogInformation(
            "Daily digest sent for {Date}: {Visits} visits, {PendingBookings} pending bookings, {PendingOrders} pending orders.",
            today, visits.Count, pendingBookings, pendingOrders.Count);
    }
}

/// <summary>
/// Resolves the shop's time zone once, falling back to UTC when the host does
/// not know the configured id, so a bad setting never stops the digest.
/// </summary>
public static class DigestClock
{
    public static TimeZoneInfo Resolve(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return TimeZoneInfo.Utc;
        }

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Utc;
        }
        catch (InvalidTimeZoneException)
        {
            return TimeZoneInfo.Utc;
        }
    }
}
