using Refit;

namespace BuildingBlocks.Infrastructure.HttpClients;

/// <summary>
/// Interface Refit pour communication avec Catalog Service
/// </summary>
public interface ICatalogClient
{
    [Get("/api/products/{id}")]
    Task<ProductDto> GetProductByIdAsync(Guid id);

    [Get("/api/products")]
    Task<List<ProductDto>> GetProductsAsync([Query] List<Guid> ids);

    [Post("/api/products/{id}/check-stock")]
    Task<StockCheckResponse> CheckStockAvailabilityAsync(Guid id, [Body] StockCheckRequest request);

    [Post("/api/products/{id}/deduct-stock")]
    Task<ApiResponse<bool>> DeductStockAsync(Guid id, [Body] DeductStockRequest request);

    [Post("/api/products/{id}/restore-stock")]
    Task<ApiResponse<bool>> RestoreStockAsync(Guid id, [Body] RestoreStockRequest request);

    [Get("/api/products/{id}/price")]
    Task<decimal> GetProductPriceAsync(Guid id);
}

/// <summary>
/// Interface Refit pour communication avec Cart Service
/// </summary>
public interface ICartClient
{
    [Get("/api/cart")]
    Task<CartDto> GetCartAsync([Header("Authorization")] string authorization);

    [Get("/api/cart/totals")]
    Task<CartTotalsDto> GetCartTotalsAsync([Header("Authorization")] string authorization);

    [Delete("/api/cart")]
    Task<ApiResponse<bool>> ClearCartAsync([Header("Authorization")] string authorization);

    [Post("/api/cart/items")]
    Task<ApiResponse<bool>> AddItemAsync([Header("Authorization")] string authorization, [Body] AddCartItemRequest request);

    [Put("/api/cart/items/{productId}")]
    Task<ApiResponse<bool>> UpdateItemQuantityAsync(
        [Header("Authorization")] string authorization,
        Guid productId,
        [Body] UpdateQuantityRequest request);

    [Delete("/api/cart/items/{productId}")]
    Task<ApiResponse<bool>> RemoveItemAsync([Header("Authorization")] string authorization, Guid productId);
}

/// <summary>
/// Interface Refit pour communication avec Order Service
/// </summary>
public interface IOrderClient
{
    [Get("/api/orders/{id}")]
    Task<OrderDto> GetOrderByIdAsync(Guid id, [Header("Authorization")] string authorization);

    [Get("/api/orders")]
    Task<PaginatedResult<OrderDto>> GetOrdersAsync(
        [Header("Authorization")] string authorization,
        [Query] int page = 1,
        [Query] int pageSize = 20);

    [Put("/api/orders/{id}/status")]
    Task<ApiResponse<bool>> UpdateOrderStatusAsync(
        Guid id,
        [Body] UpdateOrderStatusRequest request,
        [Header("Authorization")] string authorization);

    [Post("/api/orders/{id}/cancel")]
    Task<ApiResponse<bool>> CancelOrderAsync(
        Guid id,
        [Body] CancelOrderRequest request,
        [Header("Authorization")] string authorization);
}

/// <summary>
/// Interface Refit pour communication avec Identity Service
/// </summary>
public interface IIdentityClient
{
    [Get("/api/users/{id}")]
    Task<UserDto> GetUserByIdAsync(string id);

    [Get("/api/users")]
    Task<List<UserDto>> GetUsersByIdsAsync([Query(CollectionFormat.Multi)] List<string> ids);

    [Get("/api/users/{id}/email")]
    Task<string> GetUserEmailAsync(string id);
}

/// <summary>
/// Interface Refit pour communication avec Payment Service
/// </summary>
public interface IPaymentClient
{
    [Post("/api/payments/process")]
    Task<PaymentProcessResponse> ProcessPaymentAsync([Body] ProcessPaymentRequest request);

    [Get("/api/payments/{id}")]
    Task<PaymentDto> GetPaymentByIdAsync(Guid id);

    [Post("/api/payments/{id}/refund")]
    Task<ApiResponse<bool>> RefundPaymentAsync(Guid id, [Body] RefundRequest request);
}

/// <summary>
/// Interface Refit pour communication avec Notification Service
/// </summary>
public interface INotificationClient
{
    [Post("/api/notifications/send")]
    Task<ApiResponse<bool>> SendEmailAsync([Body] SendEmailRequest request);

    [Get("/api/notifications/logs")]
    Task<PaginatedResult<NotificationLogDto>> GetLogsAsync(
        [Query] int page = 1,
        [Query] int pageSize = 20,
        [Query] string? status = null);
}

// ==================== DTOs ====================

public class ProductDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int StockQuantity { get; set; }
    public bool IsAvailable { get; set; }
}

public class StockCheckRequest
{
    public int RequiredQuantity { get; set; }
}

public class StockCheckResponse
{
    public bool IsAvailable { get; set; }
    public int AvailableQuantity { get; set; }
}

public class DeductStockRequest
{
    public int Quantity { get; set; }
    public string Reason { get; set; } = "Order";
    public Guid? OrderId { get; set; }
}

public class RestoreStockRequest
{
    public int Quantity { get; set; }
    public string Reason { get; set; } = "Order Cancelled";
    public Guid? OrderId { get; set; }
}

public class CartDto
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public List<CartItemDto> Items { get; set; } = new();
    public int ItemCount { get; set; }
    public decimal Subtotal { get; set; }
}

public class CartItemDto
{
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Total { get; set; }
}

public class CartTotalsDto
{
    public decimal Subtotal { get; set; }
    public decimal ShippingCost { get; set; }
    public decimal Tax { get; set; }
    public decimal Total { get; set; }
}

public class AddCartItemRequest
{
    public Guid ProductId { get; set; }
    public int Quantity { get; set; }
}

public class UpdateQuantityRequest
{
    public int Quantity { get; set; }
}

public class OrderDto
{
    public Guid Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public List<OrderItemDto> Items { get; set; } = new();
}

public class OrderItemDto
{
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal Price { get; set; }
}

public class UpdateOrderStatusRequest
{
    public string Status { get; set; } = string.Empty;
    public string? Reason { get; set; }
}

public class CancelOrderRequest
{
    public string Reason { get; set; } = string.Empty;
}

public class UserDto
{
    public string Id { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
}

public class ProcessPaymentRequest
{
    public Guid OrderId { get; set; }
    public decimal Amount { get; set; }
    public string Method { get; set; } = string.Empty;
    public string Currency { get; set; } = "EUR";
}

public class PaymentProcessResponse
{
    public Guid PaymentId { get; set; }
    public bool Success { get; set; }
    public string? TransactionId { get; set; }
    public string? ErrorMessage { get; set; }
}

public class PaymentDto
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }
    public decimal Amount { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? TransactionId { get; set; }
}

public class RefundRequest
{
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public class SendEmailRequest
{
    public string To { get; set; } = string.Empty;
    public string TemplateName { get; set; } = string.Empty;
    public Dictionary<string, object> Data { get; set; } = new();
}

public class NotificationLogDto
{
    public Guid Id { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Recipient { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class ApiResponse<T>
{
    public bool Success { get; set; }
    public T? Data { get; set; }
    public string? Message { get; set; }
}

public class PaginatedResult<T>
{
    public List<T> Items { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages { get; set; }
}
