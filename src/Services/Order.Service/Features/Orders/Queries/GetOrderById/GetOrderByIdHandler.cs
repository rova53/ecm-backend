using MediatR;
using Order.Service.DTOs;
using Order.Service.Services;
using BuildingBlocks.Common.Models;

namespace Order.Service.Features.Orders.Queries.GetOrderById;

public class GetOrderByIdQuery : IRequest<ApiResponse<OrderDto>>
{
    public Guid OrderId { get; set; }
    public string UserId { get; set; } = string.Empty;
}

public class GetOrderByIdHandler : IRequestHandler<GetOrderByIdQuery, ApiResponse<OrderDto>>
{
    private readonly IOrderService _orderService;

    public GetOrderByIdHandler(IOrderService orderService)
    {
        _orderService = orderService;
    }

    public async Task<ApiResponse<OrderDto>> Handle(GetOrderByIdQuery request, CancellationToken cancellationToken)
    {
        try
        {
            var order = await _orderService.GetOrderByIdAsync(request.OrderId, request.UserId);

            if (order == null)
            {
                return ApiResponse<OrderDto>.ErrorResponse("Order not found");
            }

            var orderDto = new OrderDto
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

            return ApiResponse<OrderDto>.SuccessResponse(orderDto);
        }
        catch (Exception ex)
        {
            return ApiResponse<OrderDto>.ErrorResponse($"Error: {ex.Message}");
        }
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