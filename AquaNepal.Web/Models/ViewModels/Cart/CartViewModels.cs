namespace AquaNepal.Web.Models.ViewModels.Cart;

public class CartItemViewModel
{
    public int ProductId { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? ImagePath { get; set; }
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public int StockQuantity { get; set; }

    public decimal LineTotal => UnitPrice * Quantity;
}

public class CartViewModel
{
    public List<CartItemViewModel> Items { get; set; } = new();

    public decimal Subtotal => Items.Sum(item => item.LineTotal);
    public decimal Total => Subtotal;
    public int TotalUnits => Items.Sum(item => item.Quantity);
}

public class CartLine
{
    public int ProductId { get; set; }
    public int Quantity { get; set; }
}