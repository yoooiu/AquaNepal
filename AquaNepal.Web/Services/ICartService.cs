using AquaNepal.Web.Models.ViewModels.Cart;

namespace AquaNepal.Web.Services;

public interface ICartService
{
    Task<CartViewModel> GetCartAsync();
    Task<ServiceResult> AddAsync(int productId, int quantity);
    Task<ServiceResult> UpdateAsync(int productId, int quantity);
    Task RemoveAsync(int productId);
    Task ClearAsync();
    Task<List<CartLine>> GetLinesAsync();
}