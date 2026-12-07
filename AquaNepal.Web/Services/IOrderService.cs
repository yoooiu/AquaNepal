using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Orders;
using AquaNepal.Web.Models.ViewModels.Cart;
using AquaNepal.Web.Models.ViewModels.Products;

namespace AquaNepal.Web.Services;

/// <summary>
/// Product orders: the public request, the back-office queue and the stock
/// effects of confirming or cancelling one.
/// </summary>
public interface IOrderService
{
    Task<OrderResult> PlaceOrderAsync(string productSlug, OrderFormViewModel form);

    Task<OrderResult> PlaceOrderFromCartAsync(OrderFormViewModel form, IReadOnlyList<CartLine> lines);

    Task<OrderReceivedViewModel?> GetReceivedAsync(string referenceNumber);

    Task<OrderListViewModel> SearchAsync(OrderFilter filter);

    Task<OrderDetailsViewModel?> GetDetailsAsync(int id);

    Task<ServiceResult> ChangeStatusAsync(
        int id,
        OrderStatus status,
        string? userId,
        string? note = null,
        string? changedByName = null);

    /// <summary>Public order lookup: the reference and the phone number must both match.</summary>
    Task<TrackedOrderViewModel?> TrackAsync(string referenceNumber, string phoneNumber);

    Task<ServiceResult> SetPaidAsync(int id, bool isPaid);
}

/// <summary>Outcome of a public order request.</summary>
public class OrderResult
{
    private OrderResult(bool succeeded, IReadOnlyList<string> errors, OrderReceivedViewModel? order)
    {
        Succeeded = succeeded;
        Errors = errors;
        Order = order;
    }

    public bool Succeeded { get; }
    public IReadOnlyList<string> Errors { get; }
    public OrderReceivedViewModel? Order { get; }

    public static OrderResult Ok(OrderReceivedViewModel order) =>
        new(true, Array.Empty<string>(), order);

    public static OrderResult Fail(string error) =>
        new(false, new[] { error }, null);

    public static OrderResult Fail(IEnumerable<string> errors) =>
        new(false, errors.ToList(), null);
}
