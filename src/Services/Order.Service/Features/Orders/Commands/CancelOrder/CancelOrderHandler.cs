using MediatR;
using Order.Service.Services;
using BuildingBlocks.Common.Models;

namespace Order.Service.Features.Orders.Commands.CancelOrder;

public class CancelOrderCommand : IRequest<ApiResponse<bool>>
{
    public Guid OrderId { get; set; }
    public string UserId { get; set; } = string.Empty;
}

public class CancelOrderHandler : IRequestHandler<CancelOrderCommand, ApiResponse<bool>>
{
    private readonly IOrderService _orderService;
    private readonly ILogger<CancelOrderHandler> _logger;

    public CancelOrderHandler(IOrderService orderService, ILogger<CancelOrderHandler> logger)
    {
        _orderService = orderService;
        _logger = logger;
    }

    public async Task<ApiResponse<bool>> Handle(CancelOrderCommand request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _orderService.CancelOrderAsync(request.OrderId, request.UserId);

            if (result)
            {
                _logger.LogInformation("Order {OrderId} cancelled by user {UserId}", request.OrderId, request.UserId);
                return ApiResponse<bool>.SuccessResponse(true, "Order cancelled successfully");
            }

            return ApiResponse<bool>.ErrorResponse("Failed to cancel order. Order may not exist or cannot be cancelled.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cancelling order {OrderId}", request.OrderId);
            return ApiResponse<bool>.ErrorResponse("Failed to cancel order");
        }
    }
}