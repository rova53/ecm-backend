namespace Cart.Service.Models;

public class ShoppingCart
{
    public string UserId { get; set; } = string.Empty;
    public string? SessionId { get; set; }
    public List<CartItem> Items { get; set; } = new();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddDays(7);
}

public class CartItem
{
    public Guid ItemId { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int Quantity { get; set; }
    public string? Image { get; set; }
    public Dictionary<string, string> Variant { get; set; } = new(); // color, size, etc.
    public decimal Subtotal => Price * Quantity;
}

public class CartTotals
{
    public decimal Subtotal { get; set; }
    public decimal ShippingCost { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal Total { get; set; }
}
