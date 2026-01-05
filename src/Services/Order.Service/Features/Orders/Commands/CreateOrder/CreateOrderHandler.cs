using MediatR;
using Order.Service.DTOs;
using Order.Service.Services;
using Order.Service.Events;
using Order.Service.Events.Producers;
using BuildingBlocks.Common.Models;
using System.Security.Claims;

namespace Order.Service.Features.Orders.Commands.CreateOrder;

public class CreateOrderCommand : IRequest<ApiResponse<OrderDto>>
{
    public CreateOrderRequest Request { get; set; } = new();
    public string UserId { get; set; } = string.Empty;
}

public class CreateOrderHandler : IRequestHandler<CreateOrderCommand, ApiResponse<OrderDto>>
{
    private readonly IOrderService _orderService;
    private readonly IKafkaProducer _kafkaProducer;
    private readonly ILogger<CreateOrderHandler> _logger;

    public CreateOrderHandler(
        IOrderService orderService,
        IKafkaProducer kafkaProducer,
        ILogger<CreateOrderHandler> logger)
    {
        _orderService = orderService;
        _kafkaProducer = kafkaProducer;
        _logger = logger;
    }

    public async Task<ApiResponse<OrderDto>> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
        try
        {
            // Créer la commande
            var order = await _orderService.CreateOrderAsync(request.Request, request.UserId);

            // Publier OrderCreatedEvent vers Kafka
            var orderCreatedEvent = new OrderCreatedEvent
            {
                OrderId = order.Id,
                OrderNumber = order.OrderNumber,
                UserId = order.UserId,
                Total = order.Total,
                ItemsCount = order.Items.Count,
                PaymentMethod = order.PaymentMethod,
                CreatedAt = order.CreatedAt
            };

            await _kafkaProducer.PublishAsync("order-created", orderCreatedEvent, order.Id.ToString());

            _logger.LogInformation(
                "Order {OrderNumber} created and published to Kafka",
                order.OrderNumber);

            // Mapper vers DTO
            var orderDto = MapToDto(order);

            return ApiResponse<OrderDto>.SuccessResponse(orderDto, "Order created successfully");
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Failed to create order for user {UserId}", request.UserId);
            return ApiResponse<OrderDto>.ErrorResponse(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating order for user {UserId}", request.UserId);
            return ApiResponse<OrderDto>.ErrorResponse("Failed to create order");
        }
    }

    private OrderDto MapToDto(Models.Order order)
    {
        return new OrderDto
        {
            Id = order.Id,
            OrderNumber = order.OrderNumber,
            UserId = order.UserId,
            Items = order.Items.Select(i => new OrderItemDto
            {
                Id = i.Id,
                ProductId = i.ProductId,
                Name = i.Name,
                Price = i.Price,
                Quantity = i.Quantity,
                Variant = i.Variant,
                Subtotal = i.Subtotal
            }).ToList(),
            Subtotal = order.Subtotal,
            ShippingCost = order.ShippingCost,
            TaxAmount = order.TaxAmount,
            Total = order.Total,
            Status = order.Status.ToString(),
            ShippingAddress = MapAddressToDto(order.ShippingAddress),
            BillingAddress = order.BillingAddress != null ? MapAddressToDto(order.BillingAddress) : null,
            PaymentMethod = order.PaymentMethod,
            PaymentStatus = order.PaymentStatus.ToString(),
            TrackingNumber = order.TrackingNumber,
            CreatedAt = order.CreatedAt,
            UpdatedAt = order.UpdatedAt ?? DateTime.UtcNow
        };
    }

    private AddressDto MapAddressToDto(Models.Address address)
    {
        return new AddressDto
        {
            FirstName = address.FirstName,
            LastName = address.LastName,
            Street = address.Street,
            City = address.City,
            State = address.State,
            ZipCode = address.ZipCode,
            Country = address.Country,
            Phone = address.Phone
        };
    }
}