using AquaNepal.Web.Models.Entities;
using System.ComponentModel.DataAnnotations;

namespace AquaNepal.Web.Models.ViewModels.Orders;

public class TrackOrderViewModel
{
    [Required(ErrorMessage = "Enter the order reference.")]
    [StringLength(30)]
    [Display(Name = "Order reference")]
    public string Reference { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter the phone number used on the order.")]
    [StringLength(20)]
    [Display(Name = "Phone number")]
    public string PhoneNumber { get; set; } = string.Empty;

    /// <summary>True once a lookup has been attempted, so the page can show "not found".</summary>
    public bool Searched { get; set; }

    public TrackedOrderViewModel? Order { get; set; }

    /// <summary>Honeypot field. Real visitors never fill it in.</summary>
    [StringLength(200)]
    public string? Website { get; set; }
}

public class TrackedOrderViewModel
{
    public string ReferenceNumber { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public OrderStatus Status { get; init; }
    public FulfilmentMethod Fulfilment { get; init; }
    public string? Address { get; init; }
    public PaymentMethod PaymentMethod { get; init; }
    public bool IsPaid { get; init; }
    public decimal Subtotal { get; init; }
    public decimal DeliveryFee { get; init; }
    public decimal Total { get; init; }
    public DateTime CreatedAt { get; init; }
    public IReadOnlyList<OrderItemViewModel> Items { get; init; } =
        Array.Empty<OrderItemViewModel>();
}
