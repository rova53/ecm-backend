using Cart.Service.DTOs;

namespace Cart.Service.Services;

public interface ICatalogClient
{
    Task<ProductDto?> GetProductByIdAsync(Guid productId);
    Task<bool> CheckStockAvailabilityAsync(Guid productId, int quantity);
}
