using System.ComponentModel.DataAnnotations;

namespace AquaNepal.Web.Models.Entities;

/// <summary>
/// One status change on an order. The order itself keeps the current status;
/// this table keeps the trail customers see on the tracking timeline.
/// </summary>
public class OrderStatusHistory
{
    public int Id { get; set; }

    public int OrderId { get; set; }

    public Order? Order { get; set; }

    public OrderStatus Status { get; set; }

    [StringLength(500)]
    public string? Note { get; set; }

    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;

    [StringLength(450)]
    public string? ChangedByUserId { get; set; }

    /// <summary>Snapshot so the history stays readable if the staff account is removed.</summary>
    [StringLength(150)]
    public string? ChangedByName { get; set; }
}
