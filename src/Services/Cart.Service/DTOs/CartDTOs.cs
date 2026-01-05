namespace Cart.Service.DTOs;

public record AddToCartRequest(
    Guid ProductId,
    int Quantity,
    Dictionary<string, string>? Variant
);

public record UpdateCartItemRequest(
    int Quantity
);

public record CartDto(
    string UserId,
    string? SessionId,
    List<CartItemDto> Items,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime ExpiresAt
);

public record CartItemDto(
    Guid ItemId,
    Guid ProductId,
    string Name,
    decimal Price,
    int Quantity,
    string? Image,
    Dictionary<string, string> Variant,
    decimal Subtotal
);

public record CartTotalsDto(
    decimal Subtotal,
    decimal ShippingCost,
    decimal TaxAmount,
    decimal DiscountAmount,
    decimal Total,
    int ItemCount
);

public record MergeCartsRequest(
    string GuestSessionId,
    string UserId
);

public record ProductDto(
    Guid Id,
    string Name,
    decimal Price,
    int StockQuantity,
    bool IsAvailable,
    string? ImageUrl
);
