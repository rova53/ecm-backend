using Cart.Service.Models;

namespace Cart.Service.Events;

public class CartCreatedEvent
{
    public string UserId { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public int ItemCount { get; set; }
}

public class CartCheckoutEvent
{
    public string UserId { get; set; } = string.Empty;
    public string? SessionId { get; set; }
    public List<CheckoutItem> Items { get; set; } = new();
    public decimal Subtotal { get; set; }
    public decimal ShippingCost { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal Total { get; set; }
    public DateTime CheckoutTime { get; set; } = DateTime.UtcNow;
}

public class CheckoutItem
{
    public Guid ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int Quantity { get; set; }
    public Dictionary<string, string> Variant { get; set; } = new();
}

public class CartAbandonedEvent
{
    public string UserId { get; set; } = string.Empty;
    public string? SessionId { get; set; }
    public int ItemCount { get; set; }
    public decimal TotalValue { get; set; }
    public DateTime AbandonedAt { get; set; } = DateTime.UtcNow;
}
