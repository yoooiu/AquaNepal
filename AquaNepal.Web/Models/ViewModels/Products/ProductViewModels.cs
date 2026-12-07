using System.ComponentModel.DataAnnotations;
using AquaNepal.Web.Models.Entities;
using Microsoft.AspNetCore.Http;

namespace AquaNepal.Web.Models.ViewModels.Products;

/// <summary>Formatting shared by the product and order screens.</summary>
public static class ProductDisplay
{
    public static string Money(decimal amount) => "NPR " + amount.ToString("N0");

    public static string Stock(int quantity) => quantity <= 0
        ? "Out of stock"
        : quantity == 1 ? "1 in stock" : $"{quantity} in stock";
}

public sealed record ProductCategoryOptionViewModel(int Id, string Name);

/// <summary>How the back-office inventory list is ordered.</summary>
public enum InventorySort
{
    Name,
    StockLowest,
    StockHighest
}

/// <summary>Options for the back-office inventory list.</summary>
public class AdminProductFilter
{
    public string? Query { get; init; }
    public int? CategoryId { get; init; }
    public bool IncludeInactive { get; init; }
    public bool LowStockOnly { get; init; }
    public InventorySort Sort { get; init; } = InventorySort.Name;
    public int PageSize { get; init; } = 200;
}

/// <summary>One row of the back-office inventory list.</summary>
public class AdminProductListItemViewModel
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Slug { get; init; } = string.Empty;
    public string CategoryName { get; init; } = string.Empty;
    public string? Sku { get; init; }
    public decimal Price { get; init; }
    public string? ImagePath { get; init; }
    public int StockQuantity { get; init; }
    public int LowStockThreshold { get; init; }

    /// <summary>On-shelf units valued at the most recent purchase cost.</summary>
    public decimal StockValue { get; init; }

    public DateTime? LastMovementAt { get; init; }
    public bool IsActive { get; init; }
    public bool IsLowStock => StockQuantity <= LowStockThreshold;
}

/// <summary>One line of the recent movements panel, across all products.</summary>
public sealed record StockMovementRowViewModel(
    int Id,
    int ProductId,
    string ProductName,
    StockMovementType Type,
    int Quantity,
    string? Note,
    DateTime CreatedAt);

public class AdminProductListViewModel
{
    public IReadOnlyList<AdminProductListItemViewModel> Products { get; init; } =
        Array.Empty<AdminProductListItemViewModel>();

    public AdminProductFilter Filter { get; init; } = new();
    public IReadOnlyList<ProductCategoryOptionViewModel> Categories { get; init; } =
        Array.Empty<ProductCategoryOptionViewModel>();

    public int TotalCount { get; init; }
    public int ActiveCount { get; init; }
    public int PausedCount { get; init; }
    public int LowStockCount { get; init; }
    public int OutOfStockCount { get; init; }
    public int TotalUnits { get; init; }

    /// <summary>Value of every unit on the shelf at its last purchase cost.</summary>
    public decimal StockValue { get; init; }

    public IReadOnlyList<StockMovementRowViewModel> RecentMovements { get; init; } =
        Array.Empty<StockMovementRowViewModel>();
}

/// <summary>Used by both the create and the edit product form.</summary>
public class ProductFormViewModel
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Enter the product name.")]
    [StringLength(150)]
    [Display(Name = "Product name")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter a slug.")]
    [StringLength(160)]
    [RegularExpression("^[a-z0-9]+(?:-[a-z0-9]+)*$",
        ErrorMessage = "Use lowercase letters, numbers and single dashes only, for example led-light-90cm.")]
    [Display(Name = "Slug")]
    public string Slug { get; set; } = string.Empty;

    [Required(ErrorMessage = "Choose a category.")]
    [Display(Name = "Category")]
    public int? CategoryId { get; set; }

    [Required(ErrorMessage = "Enter a description.")]
    [StringLength(2000)]
    [Display(Name = "Description")]
    public string Description { get; set; } = string.Empty;

    [Range(0, 1_000_000, ErrorMessage = "Enter a price between 0 and 1,000,000 NPR.")]
    [Display(Name = "Price (NPR)")]
    public decimal Price { get; set; }

    [StringLength(60)]
    [Display(Name = "SKU")]
    public string? Sku { get; set; }

    [StringLength(300)]
    [Display(Name = "Photo path")]
    public string? ImagePath { get; set; }

    /// <summary>The photo chosen on this form; saved by the controller before the record is written.</summary>
    [Display(Name = "Product image")]
    public IFormFile? ImageFile { get; set; }

    [Range(0, 10_000, ErrorMessage = "Enter a low-stock level between 0 and 10,000.")]
    [Display(Name = "Low-stock level")]
    public int LowStockThreshold { get; set; } = 5;

    [Display(Name = "Sell online")]
    public bool IsActive { get; set; } = true;

    /// <summary>Only used when a product is created; later changes go through stock movements.</summary>
    [Range(0, 100_000, ErrorMessage = "Enter an opening stock between 0 and 100,000.")]
    [Display(Name = "Opening stock")]
    public int OpeningStock { get; set; }

    public IReadOnlyList<ProductCategoryOptionViewModel> Categories { get; set; } =
        Array.Empty<ProductCategoryOptionViewModel>();
}

/// <summary>Records a purchase, sale correction or return against a product.</summary>
public class StockAdjustmentViewModel
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int CurrentStock { get; set; }

    [Display(Name = "Movement")]
    public StockMovementType Type { get; set; } = StockMovementType.Purchase;

    [Range(1, 100_000, ErrorMessage = "Enter a quantity between 1 and 100,000.")]
    [Display(Name = "Quantity")]
    public int Quantity { get; set; } = 1;

    [Range(0, 1_000_000, ErrorMessage = "Enter a unit cost between 0 and 1,000,000 NPR.")]
    [Display(Name = "Unit cost (NPR)")]
    public decimal? UnitCost { get; set; }

    [Required(ErrorMessage = "Explain the change so the ledger makes sense later.")]
    [StringLength(300)]
    [Display(Name = "Note")]
    public string Note { get; set; } = string.Empty;

    public IReadOnlyList<StockMovementListItemViewModel> History { get; set; } =
        Array.Empty<StockMovementListItemViewModel>();
}

public class StockMovementListItemViewModel
{
    public int Id { get; init; }
    public StockMovementType Type { get; init; }
    public int Change { get; init; }
    public decimal? UnitCost { get; init; }
    public string? Note { get; init; }
    public string? Reference { get; init; }
    public DateTime CreatedAt { get; init; }
}

/// <summary>A category card on the public shop page.</summary>
public sealed record ShopCategoryViewModel(
    string Name,
    string Slug,
    string Description,
    string Icon,
    string Examples,
    string? ImagePath,
    int ProductCount);

/// <summary>A product card on the public shop page.</summary>
public class ShopProductViewModel
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Slug { get; init; } = string.Empty;
    public string CategoryName { get; init; } = string.Empty;

    /// <summary>Only used to widen the on-page search; not shown on the card.</summary>
    public string Description { get; init; } = string.Empty;

    public decimal Price { get; init; }
    public string? ImagePath { get; init; }
    public int StockQuantity { get; init; }

    public bool InStock => StockQuantity > 0;
}

public class ShopPageViewModel
{
    public IReadOnlyList<ShopCategoryViewModel> Categories { get; init; } =
        Array.Empty<ShopCategoryViewModel>();

    public IReadOnlyList<ShopProductViewModel> Products { get; init; } =
        Array.Empty<ShopProductViewModel>();

    /// <summary>Slug of the category the visitor is filtering by, if any.</summary>
    public string? SelectedCategorySlug { get; init; }

    public string? SelectedCategoryName { get; init; }

    /// <summary>The keyword search stored in the URL, if any.</summary>
    public string? Query { get; init; }
}

/// <summary>The order form a visitor fills in on a product page.</summary>
public class OrderFormViewModel
{
    [Required(ErrorMessage = "Enter your name.")]
    [StringLength(150)]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter a phone number.")]
    [Phone(ErrorMessage = "Enter a valid phone number.")]
    [StringLength(20)]
    [Display(Name = "Phone number")]
    public string PhoneNumber { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(256)]
    [Display(Name = "Email (for the confirmation)")]
    public string? Email { get; set; }

    [Required(ErrorMessage = "Enter your city.")]
    [StringLength(80)]
    [Display(Name = "City")]
    public string City { get; set; } = "Kathmandu";

    [Display(Name = "How would you like it?")]
    public FulfilmentMethod Fulfilment { get; set; } = FulfilmentMethod.Pickup;

    [Display(Name = "Payment method")]
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Cash;

    /// <summary>Honeypot field. Real visitors never fill it in.</summary>
    [StringLength(200)]
    public string? Website { get; set; }

    [StringLength(250)]
    [Display(Name = "Delivery address")]
    public string? Address { get; set; }

    [Range(1, 100, ErrorMessage = "Order between 1 and 100 units.")]
    [Display(Name = "Quantity")]
    public int Quantity { get; set; } = 1;

    [StringLength(1000)]
    [Display(Name = "Anything we should know?")]
    public string? Notes { get; set; }
}

/// <summary>Everything the public product page renders.</summary>
public class ProductPageViewModel
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Slug { get; init; } = string.Empty;
    public string CategoryName { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public decimal Price { get; init; }
    public string? ImagePath { get; init; }
    public string? Sku { get; init; }
    public int StockQuantity { get; init; }

    public bool InStock => StockQuantity > 0;

    public OrderFormViewModel Order { get; set; } = new();

    public IReadOnlyList<ShopProductViewModel> Related { get; set; } =
        Array.Empty<ShopProductViewModel>();

    public IReadOnlyList<ViewModels.Content.ProductReviewViewModel> Reviews { get; set; } =
        Array.Empty<ViewModels.Content.ProductReviewViewModel>();

    public double AverageRating { get; set; }

    public ViewModels.Content.ProductReviewFormViewModel Review { get; set; } = new();

    public StockAlertFormViewModel StockAlert { get; set; } = new();
}

/// <summary>Shown after an order request is stored.</summary>
public class OrderReceivedViewModel
{
    public string ReferenceNumber { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public string ProductName { get; init; } = string.Empty;
    public int Quantity { get; init; }
    public decimal Subtotal { get; init; }
    public decimal DeliveryFee { get; init; }
    public decimal Total { get; init; }
    public FulfilmentMethod Fulfilment { get; init; }
    public PaymentMethod PaymentMethod { get; init; }
    public string? Address { get; init; }
}
