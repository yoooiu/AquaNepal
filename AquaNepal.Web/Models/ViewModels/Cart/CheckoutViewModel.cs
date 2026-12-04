using AquaNepal.Web.Models.ViewModels.Orders;
using AquaNepal.Web.Models.ViewModels.Products;

namespace AquaNepal.Web.Models.ViewModels.Cart;

public class CheckoutViewModel
{
    public CartViewModel Cart { get; set; } = new();
    public OrderFormViewModel Order { get; set; } = new();
}