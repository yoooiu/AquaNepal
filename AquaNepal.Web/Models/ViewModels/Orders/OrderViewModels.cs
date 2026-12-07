using AquaNepal.Web.Models.Entities;

namespace AquaNepal.Web.Models.ViewModels.Orders;

/// <summary>Options for the back-office order list.</summary>
public class OrderFilter
{
    public string? Query { get; init; }

    /// <summary>"open" (default: pending and confirmed), "all" or a single scope.</summary>
    public string Scope { get; init; } = "open";

    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 10;
}

public class OrderListItemViewModel
{
    public int Id { get; init; }
    public string ReferenceNumber { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public string CustomerPhone { get; init; } = string.Empty;
    public OrderStatus Status { get; init; }
    public FulfilmentMethod Fulfilment { get; init; }
    public decimal Total { get; init; }
    public int ItemCount { get; init; }
    public DateTime CreatedAt { get; init; }
}

public class OrderListViewModel
{
    public IReadOnlyList<OrderListItemViewModel> Orders { get; init; } =
        Array.Empty<OrderListItemViewModel>();

    public OrderFilter Filter { get; init; } = new();
    public int TotalCount { get; init; }
    public int PendingCount { get; init; }

    public int TotalPages => Filter.PageSize <= 0
        ? 1
        : Math.Max(1, (int)Math.Ceiling(TotalCount / (double)Filter.PageSize));

    public bool HasPrevious => Filter.Page > 1;
    public bool HasNext => Filter.Page < TotalPages;
}

public class OrderItemViewModel
{
    public string ProductName { get; init; } = string.Empty;
    public int Quantity { get; init; }
    public decimal UnitPrice { get; init; }
    public decimal LineTotal { get; init; }
}

public class OrderStatusHistoryViewModel
{
    public OrderStatus Status { get; init; }
    public string? Note { get; init; }
    public DateTime ChangedAt { get; init; }
    public string? ChangedByName { get; init; }
}

public class OrderDetailsViewModel
{
    public int Id { get; init; }
    public string ReferenceNumber { get; init; } = string.Empty;
    public int CustomerId { get; init; }
    public string CustomerName { get; init; } = string.Empty;
    public string CustomerPhone { get; init; } = string.Empty;
    public string? CustomerEmail { get; init; }
    public string CustomerCity { get; init; } = string.Empty;
    public OrderStatus Status { get; init; }
    public FulfilmentMethod Fulfilment { get; init; }
    public string? Address { get; init; }
    public string? Notes { get; init; }
    public decimal Subtotal { get; init; }
    public decimal DeliveryFee { get; init; }
    public decimal Total { get; init; }
    public PaymentMethod PaymentMethod { get; init; }
    public bool IsPaid { get; init; }
    public DateTime? PaidAt { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }

    public IReadOnlyList<OrderItemViewModel> Items { get; init; } =
        Array.Empty<OrderItemViewModel>();

    public IReadOnlyList<OrderStatusHistoryViewModel> History { get; init; } =
        Array.Empty<OrderStatusHistoryViewModel>();

    public IReadOnlyList<OrderStatus> NextStatuses => OrderStatusRules.NextStatuses(Status);
}
