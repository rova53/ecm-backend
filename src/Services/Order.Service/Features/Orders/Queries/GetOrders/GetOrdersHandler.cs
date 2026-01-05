using MediatR;
using Order.Service.DTOs;
using Order.Service.Services;
using Order.Service.Models;
using BuildingBlocks.Common.Models;

namespace Order.Service.Features.Orders.Queries.GetOrders;

public class GetOrdersQuery : IRequest<ApiResponse<PaginatedResult<OrderListDto>>>
{
    public string UserId { get; set; } = string.Empty;
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public class GetOrdersHandler : IRequestHandler<GetOrdersQuery, ApiResponse<PaginatedResult<OrderListDto>>>
{
    private readonly IOrderService _orderService;

    public GetOrdersHandler(IOrderService orderService)
    {
        _orderService = orderService;
    }

    public async Task<ApiResponse<PaginatedResult<OrderListDto>>> Handle(GetOrdersQuery request, CancellationToken cancellationToken)
    {
        try
        {
            var orders = await _orderService.GetUserOrdersAsync(request.UserId, request.Page, request.PageSize);

            var orderDtos = orders.Select(o => new OrderListDto
            {
                Id = o.Id,
                OrderNumber = o.OrderNumber,
                Status = o.Status.ToString(),
                Total = o.Total,
                ItemsCount = o.Items.Count,
                CreatedAt = o.CreatedAt
            }).ToList();

            var result = new PaginatedResult<OrderListDto>
            {
                Items = orderDtos,
                PageNumber = request.Page,
                PageSize = request.PageSize,
                TotalCount = orderDtos.Count,
                TotalPages = (int)Math.Ceiling(orderDtos.Count / (double)request.PageSize)
            };

            return ApiResponse<PaginatedResult<OrderListDto>>.SuccessResponse(result);
        }
        catch (Exception ex)
        {
            return ApiResponse<PaginatedResult<OrderListDto>>.ErrorResponse($"Error: {ex.Message}");
        }
    }
}