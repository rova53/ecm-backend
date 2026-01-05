using Cart.Service.Models;

namespace Cart.Service.Services;

public interface ICartService
{
    Task<ShoppingCart?> GetCartAsync(string userId, string? sessionId = null);
    Task<ShoppingCart> AddItemAsync(string userId, Guid productId, int quantity, Dictionary<string, string>? variant, string? sessionId = null);
    Task<ShoppingCart> UpdateItemQuantityAsync(string userId, Guid itemId, int quantity, string? sessionId = null);
    Task<ShoppingCart> RemoveItemAsync(string userId, Guid itemId, string? sessionId = null);
    Task<bool> ClearCartAsync(string userId, string? sessionId = null);
    Task<ShoppingCart> MergeCartsAsync(string guestSessionId, string userId);
    Task<CartTotals> GetCartTotalsAsync(string userId, string? sessionId = null, string shippingMethod = "standard");
}
