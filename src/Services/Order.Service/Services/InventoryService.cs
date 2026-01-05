using Order.Service.DTOs;

namespace Order.Service.Services;

public interface IInventoryService
{
    Task<bool> ValidateInventoryAsync(List<CartItemDto> items);
    Task<bool> ReserveInventoryAsync(Guid orderId, List<CartItemDto> items);
    Task<bool> ReleaseInventoryAsync(Guid orderId);
}

public class InventoryService : IInventoryService
{
    private readonly ICatalogClient _catalogClient;
    private readonly ILogger<InventoryService> _logger;

    public InventoryService(ICatalogClient catalogClient, ILogger<InventoryService> logger)
    {
        _catalogClient = catalogClient;
        _logger = logger;
    }

    public async Task<bool> ValidateInventoryAsync(List<CartItemDto> items)
    {
        foreach (var item in items)
        {
            var stockCheck = await _catalogClient.CheckStockAvailabilityAsync(item.ProductId, item.Quantity);

            if (!stockCheck.Success || stockCheck.Data == null || !stockCheck.Data.IsAvailable)
            {
                _logger.LogWarning(
                    "Product {ProductId} ({Name}) is not available. Requested: {Quantity}, Available: {Available}",
                    item.ProductId, item.Name, item.Quantity, stockCheck.Data?.AvailableQuantity ?? 0);
                return false;
            }
        }

        return true;
    }

    public async Task<bool> ReserveInventoryAsync(Guid orderId, List<CartItemDto> items)
    {
        _logger.LogInformation("Reserving inventory for order {OrderId}", orderId);

        var allSuccess = true;
        foreach (var item in items)
        {
            var success = await _catalogClient.DeductStockAsync(item.ProductId, item.Quantity);
            if (!success)
            {
                _logger.LogError(
                    "Failed to reserve {Quantity} units of product {ProductId} for order {OrderId}",
                    item.Quantity, item.ProductId, orderId);
                allSuccess = false;
            }
        }

        return allSuccess;
    }

    public async Task<bool> ReleaseInventoryAsync(Guid orderId)
    {
        _logger.LogInformation("Releasing inventory for cancelled order {OrderId}", orderId);

        // TODO: Implémenter la logique de restauration du stock
        // Nécessite un endpoint dans Catalog Service pour restaurer le stock

        return true;
    }
}