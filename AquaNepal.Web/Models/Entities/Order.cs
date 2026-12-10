using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AquaNepal.Web.Models.Entities;

/// <summary>The life cycle of a product order.</summary>
public enum OrderStatus
{
    Pending = 0,
    Confirmed = 1,
    Processing = 2,
    Delivered = 3,
    Cancelled = 4,
    // Backwards-compatible alias for the earlier "Completed" status.
    Completed = Delivered,

    // Appended so existing stored values keep their meaning.
    ReadyForDelivery = 5,
    OutForDelivery = 6
}

/// <summary>How the customer wants to receive the order.</summary>
public enum FulfilmentMethod
{
    Pickup = 0,
    Delivery = 1
}

/// <summary>The payment route chosen when the request is placed.</summary>
public enum PaymentMethod
{
    Cash = 0,
    BankTransfer = 1,
    ESewa = 2,
    Khalti = 3
}

public static class PaymentMethodRules
{
    public static string Label(PaymentMethod method) => method switch
    {
                    PaymentMethod.Cash => "Cash on delivery or pickup",
            PaymentMethod.BankTransfer => "Bank transfer on delivery",
            PaymentMethod.ESewa => "eSewa on delivery",
            PaymentMethod.Khalti => "Khalti on delivery",
        _ => method.ToString()
    };
}

/// <summary>
/// The single place that decides which order changes are allowed and how a
/// status is displayed, so the service, controllers and views agree.
/// </summary>
public static class OrderStatusRules
{
    /// <summary>The normal customer-facing progress order.</summary>
    public static readonly IReadOnlyList<OrderStatus> ProgressStages = new[]
    {
        OrderStatus.Pending,
        OrderStatus.Confirmed,
        OrderStatus.Processing,
        OrderStatus.ReadyForDelivery,
        OrderStatus.OutForDelivery,
        OrderStatus.Delivered
    };

    private static readonly IReadOnlyDictionary<OrderStatus, OrderStatus[]> AllowedTransitions =
        new Dictionary<OrderStatus, OrderStatus[]>
        {
            [OrderStatus.Pending] = new[] { OrderStatus.Confirmed, OrderStatus.Cancelled },
            [OrderStatus.Confirmed] = new[] { OrderStatus.Processing, OrderStatus.Delivered, OrderStatus.Cancelled },
            [OrderStatus.Processing] = new[] { OrderStatus.ReadyForDelivery, OrderStatus.Delivered, OrderStatus.Cancelled },
            [OrderStatus.ReadyForDelivery] = new[] { OrderStatus.OutForDelivery, OrderStatus.Delivered, OrderStatus.Cancelled },
            [OrderStatus.OutForDelivery] = new[] { OrderStatus.Delivered, OrderStatus.Cancelled },
            [OrderStatus.Delivered] = Array.Empty<OrderStatus>(),
            [OrderStatus.Cancelled] = Array.Empty<OrderStatus>()
        };

    public static bool CanTransition(OrderStatus from, OrderStatus to) =>
        AllowedTransitions.TryGetValue(from, out var targets) && targets.Contains(to);

    public static IReadOnlyList<OrderStatus> NextStatuses(OrderStatus from) =>
        AllowedTransitions.TryGetValue(from, out var targets)
            ? targets
            : Array.Empty<OrderStatus>();

    public static string Label(OrderStatus status) => status switch
    {
        OrderStatus.Pending => "Pending",
        OrderStatus.Confirmed => "Confirmed",
        OrderStatus.Processing => "Processing",
        OrderStatus.ReadyForDelivery => "Ready for Delivery",
        OrderStatus.OutForDelivery => "Out for Delivery",
        OrderStatus.Delivered => "Delivered",
        OrderStatus.Cancelled => "Cancelled",
        _ => status.ToString()
    };

    public static string CssClass(OrderStatus status) => status switch
    {
        OrderStatus.Pending => "is-pending",
        OrderStatus.Confirmed => "is-confirmed",
        OrderStatus.Processing => "is-inprogress",
        OrderStatus.ReadyForDelivery => "is-inprogress",
        OrderStatus.OutForDelivery => "is-inprogress",
        OrderStatus.Delivered => "is-completed",
        OrderStatus.Cancelled => "is-cancelled",
        _ => "is-pending"
    };

    /// <summary>
    /// Statuses whose units have already left the shelf. Cancelling one of these
    /// must put them back; a pending order has not moved any stock.
    /// </summary>
    public static bool HoldsStock(OrderStatus status) =>
        status is OrderStatus.Confirmed or OrderStatus.Processing or
            OrderStatus.ReadyForDelivery or OrderStatus.OutForDelivery or OrderStatus.Delivered;
}

public static class FulfilmentRules
{
    public static string Label(FulfilmentMethod method) => method switch
    {
        FulfilmentMethod.Pickup => "Showroom pickup",
        FulfilmentMethod.Delivery => "Delivery",
        _ => method.ToString()
    };
}

/// <summary>
/// A customer's request to buy products. Placing an order does not move stock;
/// confirming it takes the units out of stock, and cancelling a confirmed order
/// puts them back. Payment happens on pickup or delivery, not online.
/// </summary>
public class Order
{
    public int Id { get; set; }

    [Required]
    [StringLength(30)]
    public string ReferenceNumber { get; set; } = string.Empty;

    public int CustomerId { get; set; }

    public Customer? Customer { get; set; }

    public OrderStatus Status { get; set; } = OrderStatus.Pending;

    public FulfilmentMethod Fulfilment { get; set; } = FulfilmentMethod.Pickup;

    /// <summary>Where to deliver; empty for showroom pickup.</summary>
    [StringLength(250)]
    public string? Address { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

    /// <summary>Product value before delivery.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal Total { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal DeliveryFee { get; set; }

    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Cash;

    public bool IsPaid { get; set; }

    public DateTime? PaidAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();

    public ICollection<OrderStatusHistory> StatusHistory { get; set; } = new List<OrderStatusHistory>();
}

/// <summary>
/// One product line on an order. The name and price are copied so later edits to
/// the catalogue never rewrite what a customer was quoted.
/// </summary>
public class OrderItem
{
    public int Id { get; set; }

    public int OrderId { get; set; }

    public Order? Order { get; set; }

    public int ProductId { get; set; }

    public Product? Product { get; set; }

    [Required]
    [StringLength(150)]
    public string ProductName { get; set; } = string.Empty;

    [Column(TypeName = "decimal(18,2)")]
    public decimal UnitPrice { get; set; }

    public int Quantity { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal LineTotal { get; set; }
}
