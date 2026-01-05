using BuildingBlocks.EventBus.Events;

namespace BuildingBlocks.EventBus.IntegrationEvents;

// ==================== USER EVENTS ====================
public class UserRegisteredEvent : IntegrationEvent
{
    public string UserId { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? TenantId { get; set; }
}

public class UserLoggedInEvent : IntegrationEvent
{
    public string UserId { get; set; } = string.Empty;
    public DateTime LoginTime { get; set; }
    public string IpAddress { get; set; } = string.Empty;
}

// ==================== PRODUCT EVENTS ====================
public class ProductCreatedEvent : IntegrationEvent
{
    public Guid ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int StockQuantity { get; set; }
}

public class ProductUpdatedEvent : IntegrationEvent
{
    public Guid ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int StockQuantity { get; set; }
}

public class StockChangedEvent : IntegrationEvent
{
    public Guid ProductId { get; set; }
    public int PreviousQuantity { get; set; }
    public int NewQuantity { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public class StockUpdatedEvent : IntegrationEvent
{
    public Guid ProductId { get; set; }
    public string Sku { get; set; } = string.Empty;
    public int NewStockQuantity { get; set; }
    public int QuantityChanged { get; set; }
    public string Operation { get; set; } = string.Empty; // "Increment", "Decrement", "Set"
    public string Source { get; set; } = string.Empty; // "Order", "Manual", "Restock"
}

public class PriceUpdatedEvent : IntegrationEvent
{
    public Guid ProductId { get; set; }
    public decimal OldPrice { get; set; }
    public decimal NewPrice { get; set; }
    public DateTime EffectiveDate { get; set; }
}

// ==================== CART EVENTS ====================
public class CartCreatedEvent : IntegrationEvent
{
    public Guid CartId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class CartUpdatedEvent : IntegrationEvent
{
    public Guid CartId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public int ItemCount { get; set; }
    public decimal TotalAmount { get; set; }
}

public class CartCheckoutEvent : IntegrationEvent
{
    public Guid CartId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public List<CartItemDto> Items { get; set; } = new();
    public decimal TotalAmount { get; set; }
    public decimal ShippingCost { get; set; }
    public decimal Tax { get; set; }
    public string PaymentMethod { get; set; } = string.Empty;
    public Guid? ShippingAddressId { get; set; }
    public Guid? BillingAddressId { get; set; }
    public int ItemsCount { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CartAbandonedEvent : IntegrationEvent
{
    public Guid CartId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public DateTime AbandonedAt { get; set; }
}

// ==================== ORDER EVENTS ====================
public class OrderCreatedEvent : IntegrationEvent
{
    public Guid OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public List<OrderItemDto> Items { get; set; } = new();
    public string ShippingAddress { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class OrderShippedEvent : IntegrationEvent
{
    public Guid OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string TrackingNumber { get; set; } = string.Empty;
    public string Carrier { get; set; } = string.Empty;
    public DateTime ShippedAt { get; set; }
    public DateTime? EstimatedDelivery { get; set; }
}

public class OrderStatusChangedEvent : IntegrationEvent
{
    public Guid OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string PreviousStatus { get; set; } = string.Empty;
    public string NewStatus { get; set; } = string.Empty;
}

public class OrderCancelledEvent : IntegrationEvent
{
    public Guid OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
}

// ==================== PAYMENT EVENTS ====================
public class PaymentInitiatedEvent : IntegrationEvent
{
    public Guid PaymentId { get; set; }
    public Guid OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Method { get; set; } = string.Empty;
    public string Currency { get; set; } = "EUR";
}

public class PaymentFailedEvent : IntegrationEvent
{
    public Guid PaymentId { get; set; }
    public Guid OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
    public string ErrorCode { get; set; } = string.Empty;
    public DateTime FailedAt { get; set; }
}

public class PaymentCompletedEvent : IntegrationEvent
{
    public Guid PaymentId { get; set; }
    public Guid OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string TransactionId { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Method { get; set; } = string.Empty;
}

// ==================== DTOs ====================
public class CartItemDto
{
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public class OrderItemDto
{
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal Price { get; set; }
    public decimal Total => Quantity * Price;
}

// ==================== CONFIG EVENTS ====================
public class TenantConfigUpdatedEvent : IntegrationEvent
{
    public string TenantId { get; set; } = string.Empty;
    public string TenantName { get; set; } = string.Empty;
    public Dictionary<string, string> UpdatedSettings { get; set; } = new();
}
