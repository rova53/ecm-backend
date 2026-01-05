using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MediatR;
using Order.Service.DTOs;
using Order.Service.Features.Orders.Commands.CreateOrder;
using Order.Service.Features.Orders.Commands.CancelOrder;
using Order.Service.Features.Orders.Queries.GetOrders;
using Order.Service.Features.Orders.Queries.GetOrderById;
using System.Security.Claims;

namespace Order.Service.Controllers;

[ApiController]
[Route("api/orders")]
[Authorize]
public class OrdersController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<OrdersController> _logger;

    public OrdersController(IMediator mediator, ILogger<OrdersController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    /// <summary>
    /// Créer une nouvelle commande
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateOrder([FromBody] CreateOrderRequest request)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "anonymous";

        var command = new CreateOrderCommand
        {
            Request = request,
            UserId = userId
        };

        var result = await _mediator.Send(command);

        if (!result.Success)
        {
            return BadRequest(result);
        }

        return CreatedAtAction(nameof(GetOrderById), new { id = result.Data!.Id }, result);
    }

    /// <summary>
    /// Récupérer toutes les commandes de l'utilisateur
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetOrders([FromQuery] int page = 1, [FromQuery] int pageSize = 10)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "anonymous";

        var query = new GetOrdersQuery
        {
            UserId = userId,
            Page = page,
            PageSize = pageSize
        };

        var result = await _mediator.Send(query);

        return result.Success ? Ok(result) : BadRequest(result);
    }

    /// <summary>
    /// Récupérer le détail d'une commande
    /// </summary>
    [HttpGet("{id}")]
    public async Task<IActionResult> GetOrderById(Guid id)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "anonymous";

        var query = new GetOrderByIdQuery
        {
            OrderId = id,
            UserId = userId
        };

        var result = await _mediator.Send(query);

        if (!result.Success)
        {
            return NotFound(result);
        }

        return Ok(result);
    }

    /// <summary>
    /// Annuler une commande
    /// </summary>
    [HttpPut("{id}/cancel")]
    public async Task<IActionResult> CancelOrder(Guid id)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "anonymous";

        var command = new CancelOrderCommand
        {
            OrderId = id,
            UserId = userId
        };

        var result = await _mediator.Send(command);

        return result.Success ? Ok(result) : BadRequest(result);
    }

    /// <summary>
    /// Récupérer le suivi d'une commande
    /// </summary>
    [HttpGet("{id}/track")]
    public async Task<IActionResult> TrackOrder(Guid id)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "anonymous";

        var query = new GetOrderByIdQuery
        {
            OrderId = id,
            UserId = userId
        };

        var result = await _mediator.Send(query);

        if (!result.Success || result.Data == null)
        {
            return NotFound(result);
        }

        var tracking = new OrderTrackingDto
        {
            OrderNumber = result.Data.OrderNumber,
            Status = result.Data.Status,
            TrackingNumber = result.Data.TrackingNumber,
            Events = GenerateTrackingEvents(result.Data)
        };

        return Ok(BuildingBlocks.Common.Models.ApiResponse<OrderTrackingDto>.SuccessResponse(tracking));
    }

    /// <summary>
    /// Télécharger la facture (mock)
    /// </summary>
    [HttpGet("{id}/invoice")]
    public async Task<IActionResult> GetInvoice(Guid id)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "anonymous";

        var query = new GetOrderByIdQuery
        {
            OrderId = id,
            UserId = userId
        };

        var result = await _mediator.Send(query);

        if (!result.Success || result.Data == null)
        {
            return NotFound(result);
        }

        // TODO: Générer un vrai PDF avec iText7 ou DinkToPdf
        var invoiceContent = $"FACTURE - {result.Data.OrderNumber}\n\n" +
                           $"Total: {result.Data.Total}€\n" +
                           $"Date: {result.Data.CreatedAt:dd/MM/yyyy}\n\n" +
                           $"Articles:\n" +
                           string.Join("\n", result.Data.Items.Select(i => $"- {i.Name} x{i.Quantity}: {i.Subtotal}€"));

        var bytes = System.Text.Encoding.UTF8.GetBytes(invoiceContent);
        return File(bytes, "text/plain", $"invoice-{result.Data.OrderNumber}.txt");
    }

    private List<TrackingEvent> GenerateTrackingEvents(OrderDto order)
    {
        var events = new List<TrackingEvent>
        {
            new TrackingEvent
            {
                Status = "Pending",
                Timestamp = order.CreatedAt,
                Description = "Commande créée"
            }
        };

        if (order.Status == "Confirmed" || order.Status == "Shipped" || order.Status == "Delivered")
        {
            events.Add(new TrackingEvent
            {
                Status = "Confirmed",
                Timestamp = order.CreatedAt.AddHours(1),
                Description = "Commande confirmée"
            });
        }

        if (order.Status == "Shipped" || order.Status == "Delivered")
        {
            events.Add(new TrackingEvent
            {
                Status = "Shipped",
                Timestamp = order.CreatedAt.AddDays(1),
                Description = $"Commande expédiée - N° de suivi: {order.TrackingNumber}"
            });
        }

        if (order.Status == "Delivered")
        {
            events.Add(new TrackingEvent
            {
                Status = "Delivered",
                Timestamp = order.CreatedAt.AddDays(3),
                Description = "Commande livrée"
            });
        }

        if (order.Status == "Cancelled")
        {
            events.Add(new TrackingEvent
            {
                Status = "Cancelled",
                Timestamp = order.UpdatedAt,
                Description = "Commande annulée"
            });
        }

        return events;
    }
}