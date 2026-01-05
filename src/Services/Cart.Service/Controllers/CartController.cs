using Cart.Service.DTOs;
using Cart.Service.Events;
using Cart.Service.Services;
using BuildingBlocks.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace Cart.Service.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CartController : ControllerBase
{
    private readonly ICartService _cartService;
    private readonly IKafkaProducer _kafkaProducer;
    private readonly ILogger<CartController> _logger;

    public CartController(
        ICartService cartService,
        IKafkaProducer kafkaProducer,
        ILogger<CartController> logger)
    {
        _cartService = cartService;
        _kafkaProducer = kafkaProducer;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<CartDto>>> GetCart([FromQuery] string? sessionId = null)
    {
        try
        {
            var userId = GetUserId();
            var cart = await _cartService.GetCartAsync(userId, sessionId);

            if (cart == null)
            {
                return Ok(ApiResponse<CartDto>.SuccessResponse(null!, "Cart is empty"));
            }

            var cartDto = MapToCartDto(cart);
            return Ok(ApiResponse<CartDto>.SuccessResponse(cartDto));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting cart");
            return BadRequest(ApiResponse<CartDto>.ErrorResponse("Failed to get cart", new List<string> { ex.Message }));
        }
    }

    [HttpPost("items")]
    public async Task<ActionResult<ApiResponse<CartDto>>> AddItem(
        [FromBody] AddToCartRequest request,
        [FromQuery] string? sessionId = null)
    {
        try
        {
            var userId = GetUserId();
            var cart = await _cartService.AddItemAsync(
                userId,
                request.ProductId,
                request.Quantity,
                request.Variant,
                sessionId);

            var cartDto = MapToCartDto(cart);

            // Publish cart created event if this is a new cart
            if (cart.Items.Count == request.Quantity)
            {
                await _kafkaProducer.PublishAsync(
                    "cart-created",
                    userId,
                    new CartCreatedEvent
                    {
                        UserId = userId,
                        CreatedAt = cart.CreatedAt,
                        ItemCount = cart.Items.Count
                    });
            }

            return Ok(ApiResponse<CartDto>.SuccessResponse(cartDto, "Item added to cart"));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<CartDto>.ErrorResponse(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding item to cart");
            return BadRequest(ApiResponse<CartDto>.ErrorResponse("Failed to add item to cart", new List<string> { ex.Message }));
        }
    }

    [HttpPut("items/{itemId}")]
    public async Task<ActionResult<ApiResponse<CartDto>>> UpdateItemQuantity(
        Guid itemId,
        [FromBody] UpdateCartItemRequest request,
        [FromQuery] string? sessionId = null)
    {
        try
        {
            var userId = GetUserId();
            var cart = await _cartService.UpdateItemQuantityAsync(userId, itemId, request.Quantity, sessionId);

            var cartDto = MapToCartDto(cart);
            return Ok(ApiResponse<CartDto>.SuccessResponse(cartDto, "Item quantity updated"));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<CartDto>.ErrorResponse(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating item quantity");
            return BadRequest(ApiResponse<CartDto>.ErrorResponse("Failed to update item", new List<string> { ex.Message }));
        }
    }

    [HttpDelete("items/{itemId}")]
    public async Task<ActionResult<ApiResponse<CartDto>>> RemoveItem(
        Guid itemId,
        [FromQuery] string? sessionId = null)
    {
        try
        {
            var userId = GetUserId();
            var cart = await _cartService.RemoveItemAsync(userId, itemId, sessionId);

            var cartDto = MapToCartDto(cart);
            return Ok(ApiResponse<CartDto>.SuccessResponse(cartDto, "Item removed from cart"));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<CartDto>.ErrorResponse(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing item from cart");
            return BadRequest(ApiResponse<CartDto>.ErrorResponse("Failed to remove item", new List<string> { ex.Message }));
        }
    }

    [HttpDelete]
    public async Task<ActionResult<ApiResponse<bool>>> ClearCart([FromQuery] string? sessionId = null)
    {
        try
        {
            var userId = GetUserId();
            var result = await _cartService.ClearCartAsync(userId, sessionId);

            return Ok(ApiResponse<bool>.SuccessResponse(result, "Cart cleared"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error clearing cart");
            return BadRequest(ApiResponse<bool>.ErrorResponse("Failed to clear cart", new List<string> { ex.Message }));
        }
    }

    [HttpPost("merge")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<CartDto>>> MergeCarts([FromBody] MergeCartsRequest request)
    {
        try
        {
            var cart = await _cartService.MergeCartsAsync(request.GuestSessionId, request.UserId);

            var cartDto = MapToCartDto(cart);
            return Ok(ApiResponse<CartDto>.SuccessResponse(cartDto, "Carts merged successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error merging carts");
            return BadRequest(ApiResponse<CartDto>.ErrorResponse("Failed to merge carts", new List<string> { ex.Message }));
        }
    }

    [HttpGet("totals")]
    public async Task<ActionResult<ApiResponse<CartTotalsDto>>> GetCartTotals(
        [FromQuery] string? sessionId = null,
        [FromQuery] string shippingMethod = "standard")
    {
        try
        {
            var userId = GetUserId();
            var cart = await _cartService.GetCartAsync(userId, sessionId);

            if (cart == null || !cart.Items.Any())
            {
                return Ok(ApiResponse<CartTotalsDto>.SuccessResponse(
                    new CartTotalsDto(0, 0, 0, 0, 0, 0),
                    "Cart is empty"));
            }

            var totals = await _cartService.GetCartTotalsAsync(userId, sessionId, shippingMethod);

            var totalsDto = new CartTotalsDto(
                totals.Subtotal,
                totals.ShippingCost,
                totals.TaxAmount,
                totals.DiscountAmount,
                totals.Total,
                cart.Items.Sum(i => i.Quantity)
            );

            return Ok(ApiResponse<CartTotalsDto>.SuccessResponse(totalsDto));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating cart totals");
            return BadRequest(ApiResponse<CartTotalsDto>.ErrorResponse("Failed to calculate totals", new List<string> { ex.Message }));
        }
    }

    [HttpPost("checkout")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<bool>>> Checkout([FromQuery] string? sessionId = null)
    {
        try
        {
            var userId = GetUserId();
            var cart = await _cartService.GetCartAsync(userId, sessionId);

            if (cart == null || !cart.Items.Any())
            {
                return BadRequest(ApiResponse<bool>.ErrorResponse("Cart is empty"));
            }

            var totals = await _cartService.GetCartTotalsAsync(userId, sessionId);

            // Publish checkout event to Kafka
            var checkoutEvent = new CartCheckoutEvent
            {
                UserId = userId,
                SessionId = sessionId,
                Items = cart.Items.Select(i => new CheckoutItem
                {
                    ProductId = i.ProductId,
                    Name = i.Name,
                    Price = i.Price,
                    Quantity = i.Quantity,
                    Variant = i.Variant
                }).ToList(),
                Subtotal = totals.Subtotal,
                ShippingCost = totals.ShippingCost,
                TaxAmount = totals.TaxAmount,
                Total = totals.Total,
                CheckoutTime = DateTime.UtcNow
            };

            await _kafkaProducer.PublishAsync("cart-checkout", userId, checkoutEvent);

            _logger.LogInformation($"Cart checkout event published for user {userId}");

            return Ok(ApiResponse<bool>.SuccessResponse(true, "Checkout initiated successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during checkout");
            return BadRequest(ApiResponse<bool>.ErrorResponse("Failed to checkout", new List<string> { ex.Message }));
        }
    }

    private string GetUserId()
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                     ?? User.FindFirst("sub")?.Value
                     ?? "anonymous";
        return userId;
    }

    private CartDto MapToCartDto(Models.ShoppingCart cart)
    {
        return new CartDto(
            cart.UserId,
            cart.SessionId,
            cart.Items.Select(i => new CartItemDto(
                i.ItemId,
                i.ProductId,
                i.Name,
                i.Price,
                i.Quantity,
                i.Image,
                i.Variant,
                i.Subtotal
            )).ToList(),
            cart.CreatedAt,
            cart.UpdatedAt,
            cart.ExpiresAt
        );
    }
}
