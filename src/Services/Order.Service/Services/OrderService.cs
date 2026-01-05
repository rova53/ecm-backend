using Order.Service.DTOs;
using Order.Service.Models;
using Order.Service.Data;
using BuildingBlocks.Infrastructure.Repositories;
using BuildingBlocks.Infrastructure.UnitOfWork;
using Microsoft.EntityFrameworkCore;

namespace Order.Service.Services;

public interface IOrderService
{
    Task<Models.Order> CreateOrderAsync(CreateOrderRequest request, string userId);
    Task<Models.Order?> GetOrderByIdAsync(Guid orderId, string userId);
    Task<List<Models.Order>> GetUserOrdersAsync(string userId, int page = 1, int pageSize = 10);
    Task<bool> CancelOrderAsync(Guid orderId, string userId);
    Task<bool> UpdateOrderStatusAsync(Guid orderId, OrderStatus newStatus);
    Task<string> GenerateOrderNumberAsync();
}

public class OrderService : IOrderService
{
    private readonly IRepository<Models.Order> _orderRepository;
    private readonly IRepository<UserAddress> _addressRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICartClient _cartClient;
    private readonly ICatalogClient _catalogClient;
    private readonly ILogger<OrderService> _logger;

    public OrderService(
        IRepository<Models.Order> orderRepository,
        IRepository<UserAddress> addressRepository,
        IUnitOfWork unitOfWork,
        ICartClient cartClient,
        ICatalogClient catalogClient,
        ILogger<OrderService> logger)
    {
        _orderRepository = orderRepository;
        _addressRepository = addressRepository;
        _unitOfWork = unitOfWork;
        _cartClient = cartClient;
        _catalogClient = catalogClient;
        _logger = logger;
    }

    public async Task<Models.Order> CreateOrderAsync(CreateOrderRequest request, string userId)
    {
        // 1. Récupérer le panier
        var cartResponse = await _cartClient.GetCartAsync(userId, request.SessionId);
        if (!cartResponse.Success || cartResponse.Data == null || !cartResponse.Data.Items.Any())
        {
            throw new InvalidOperationException("Cart is empty or not found");
        }

        var cart = cartResponse.Data;

        // 2. Vérifier le stock pour chaque article
        foreach (var item in cart.Items)
        {
            var stockCheck = await _catalogClient.CheckStockAvailabilityAsync(item.ProductId, item.Quantity);
            if (!stockCheck.Success || stockCheck.Data == null || !stockCheck.Data.IsAvailable)
            {
                throw new InvalidOperationException($"Product {item.Name} is out of stock");
            }
        }

        // 3. Résoudre les adresses
        var shippingAddress = await ResolveAddressAsync(request.ShippingAddressId, request.ShippingAddress, userId);
        var billingAddress = await ResolveAddressAsync(request.BillingAddressId, request.BillingAddress, userId);

        if (shippingAddress == null || billingAddress == null)
        {
            throw new InvalidOperationException("Invalid shipping or billing address");
        }

        // 4. Calculer les totaux
        var totalsResponse = await _cartClient.GetCartTotalsAsync(userId, request.SessionId);
        if (!totalsResponse.Success || totalsResponse.Data == null)
        {
            throw new InvalidOperationException("Failed to calculate cart totals");
        }

        var totals = totalsResponse.Data;

        // 5. Générer le numéro de commande
        var orderNumber = await GenerateOrderNumberAsync();

        // 6. Créer la commande
        var order = new Models.Order
        {
            OrderNumber = orderNumber,
            UserId = userId,
            Status = OrderStatus.Pending,
            PaymentStatus = PaymentStatus.Pending,
            PaymentMethod = request.PaymentMethod,
            Subtotal = totals.Subtotal,
            ShippingCost = totals.ShippingCost,
            TaxAmount = totals.TaxAmount,
            Total = totals.Total,
            ShippingAddress = shippingAddress,
            BillingAddress = billingAddress,
            Items = cart.Items.Select(item => new OrderItem
            {
                ProductId = item.ProductId,
                Name = item.Name,
                Price = item.Price,
                Quantity = item.Quantity,
                Variant = item.Variant
            }).ToList()
        };

        await _orderRepository.AddAsync(order);
        await _unitOfWork.SaveChangesAsync();

        // 7. Déduire le stock
        foreach (var item in order.Items)
        {
            var deductSuccess = await _catalogClient.DeductStockAsync(item.ProductId, item.Quantity);
            if (!deductSuccess)
            {
                _logger.LogWarning("Failed to deduct stock for product {ProductId}", item.ProductId);
            }
        }

        // 8. Vider le panier
        await _cartClient.ClearCartAsync(userId, request.SessionId);

        _logger.LogInformation("Order {OrderNumber} created successfully for user {UserId}", orderNumber, userId);

        return order;
    }

    public async Task<Models.Order?> GetOrderByIdAsync(Guid orderId, string userId)
    {
        var order = await _orderRepository.GetByIdAsync(orderId);
        if (order == null || order.UserId != userId)
        {
            return null;
        }

        return order;
    }

    public async Task<List<Models.Order>> GetUserOrdersAsync(string userId, int page = 1, int pageSize = 10)
    {
        var orders = await _orderRepository
            .GetQueryable()
            .Where(o => o.UserId == userId)
            .OrderByDescending(o => o.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return orders;
    }

    public async Task<bool> CancelOrderAsync(Guid orderId, string userId)
    {
        var order = await _orderRepository.GetByIdAsync(orderId);
        if (order == null || order.UserId != userId)
        {
            return false;
        }

        if (order.Status != OrderStatus.Pending && order.Status != OrderStatus.Confirmed)
        {
            _logger.LogWarning("Cannot cancel order {OrderId} with status {Status}", orderId, order.Status);
            return false;
        }

        order.Status = OrderStatus.Cancelled;
        await _orderRepository.UpdateAsync(order);
        await _unitOfWork.SaveChangesAsync();

        _logger.LogInformation("Order {OrderId} cancelled by user {UserId}", orderId, userId);

        return true;
    }

    public async Task<bool> UpdateOrderStatusAsync(Guid orderId, OrderStatus newStatus)
    {
        var order = await _orderRepository.GetByIdAsync(orderId);
        if (order == null)
        {
            return false;
        }

        order.Status = newStatus;

        // Générer tracking number si status = Shipped
        if (newStatus == OrderStatus.Shipped && string.IsNullOrEmpty(order.TrackingNumber))
        {
            order.TrackingNumber = $"TRK-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString().Substring(0, 8).ToUpper()}";
        }

        await _orderRepository.UpdateAsync(order);
        await _unitOfWork.SaveChangesAsync();

        return true;
    }

    public async Task<string> GenerateOrderNumberAsync()
    {
        var today = DateTime.UtcNow.ToString("yyyyMMdd");
        var ordersToday = await _orderRepository
            .GetQueryable()
            .Where(o => o.OrderNumber.StartsWith($"ORD-{today}"))
            .CountAsync();

        var sequence = (ordersToday + 1).ToString("D3");
        return $"ORD-{today}-{sequence}";
    }

    private async Task<Address?> ResolveAddressAsync(Guid? addressId, AddressDto? addressDto, string userId)
    {
        if (addressId.HasValue)
        {
            var userAddress = await _addressRepository.GetByIdAsync(addressId.Value);
            if (userAddress != null && userAddress.UserId == userId)
            {
                // Convert UserAddress to Address (owned entity)
                return new Address
                {
                    FirstName = userAddress.FirstName,
                    LastName = userAddress.LastName,
                    Street = userAddress.Street,
                    City = userAddress.City,
                    State = userAddress.State,
                    ZipCode = userAddress.ZipCode,
                    Country = userAddress.Country,
                    Phone = userAddress.Phone
                };
            }
        }

        if (addressDto != null)
        {
            return new Address
            {
                FirstName = addressDto.FirstName,
                LastName = addressDto.LastName,
                Street = addressDto.Street,
                City = addressDto.City,
                State = addressDto.State,
                ZipCode = addressDto.ZipCode,
                Country = addressDto.Country,
                Phone = addressDto.Phone
            };
        }

        return null;
    }
}