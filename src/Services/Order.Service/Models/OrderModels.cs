using BuildingBlocks.Common.Models;

namespace Order.Service.Models;

public class Order : BaseEntity
{
    public string OrderNumber { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public List<OrderItem> Items { get; set; } = new();
    public decimal Subtotal { get; set; }
    public decimal ShippingCost { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal Total { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Pending;

    // Adresses embedded
    public Address ShippingAddress { get; set; } = new();
    public Address BillingAddress { get; set; } = new();

    // Paiement
    public string PaymentMethod { get; set; } = string.Empty;
    public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Pending;

    // Livraison
    public string? TrackingNumber { get; set; }

    public string? TenantId { get; set; }
}

public class OrderItem : BaseEntity
{
    public Guid OrderId { get; set; }
    public Order? Order { get; set; }
    public Guid ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int Quantity { get; set; }
    public Dictionary<string, string> Variant { get; set; } = new();
    public decimal Subtotal => Price * Quantity;
}

// Address pour owned entity (embedded dans Order) - SANS BaseEntity
public class Address
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Street { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string ZipCode { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
}

// UserAddress pour le carnet d'adresses (entité séparée) - AVEC BaseEntity
public class UserAddress : BaseEntity
{
    public string UserId { get; set; } = string.Empty;
    public AddressType Type { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Street { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string ZipCode { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
}

public enum OrderStatus
{
    Pending,
    Confirmed,
    Shipped,
    Delivered,
    Cancelled
}

public enum PaymentStatus
{
    Pending,
    Completed,
    Failed,
    Refunded
}

public enum AddressType
{
    Shipping,
    Billing,
    Both
}

// Table pour stocker les MessageIds traités (idempotence)
public class ProcessedMessage : BaseEntity
{
    public string MessageId { get; set; } = string.Empty;
    public string Topic { get; set; } = string.Empty;
    public DateTime ProcessedAt { get; set; }
}
