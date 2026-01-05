using Cart.Service.Models;
using Microsoft.Extensions.Caching.Distributed;
using Newtonsoft.Json;

namespace Cart.Service.Services;

public class CartService : ICartService
{
    private readonly IDistributedCache _cache;
    private readonly ICatalogClient _catalogClient;
    private readonly IPricingService _pricingService;
    private readonly ILogger<CartService> _logger;
    private static readonly TimeSpan CartExpiration = TimeSpan.FromDays(7);

    public CartService(
        IDistributedCache cache,
        ICatalogClient catalogClient,
        IPricingService pricingService,
        ILogger<CartService> logger)
    {
        _cache = cache;
        _catalogClient = catalogClient;
        _pricingService = pricingService;
        _logger = logger;
    }

    public async Task<ShoppingCart?> GetCartAsync(string userId, string? sessionId = null)
    {
        var key = GetCartKey(userId, sessionId);
        var cartJson = await _cache.GetStringAsync(key);

        if (string.IsNullOrEmpty(cartJson))
            return null;

        return JsonConvert.DeserializeObject<ShoppingCart>(cartJson);
    }

    public async Task<ShoppingCart> AddItemAsync(string userId, Guid productId, int quantity, Dictionary<string, string>? variant, string? sessionId = null)
    {
        // Check stock availability
        var stockAvailable = await _catalogClient.CheckStockAvailabilityAsync(productId, quantity);
        if (!stockAvailable)
        {
            throw new InvalidOperationException($"Product {productId} is not available or insufficient stock");
        }

        // Get product details
        var product = await _catalogClient.GetProductByIdAsync(productId);
        if (product == null)
        {
            throw new InvalidOperationException($"Product {productId} not found");
        }

        // Get or create cart
        var cart = await GetCartAsync(userId, sessionId) ?? new ShoppingCart
        {
            UserId = userId,
            SessionId = sessionId,
            CreatedAt = DateTime.UtcNow
        };

        // Check if item already exists
        var existingItem = cart.Items.FirstOrDefault(i =>
            i.ProductId == productId &&
            DictionariesEqual(i.Variant, variant ?? new Dictionary<string, string>()));

        if (existingItem != null)
        {
            existingItem.Quantity += quantity;
        }
        else
        {
            cart.Items.Add(new CartItem
            {
                ProductId = productId,
                Name = product.Name,
                Price = product.Price,
                Quantity = quantity,
                Image = product.ImageUrl,
                Variant = variant ?? new Dictionary<string, string>()
            });
        }

        cart.UpdatedAt = DateTime.UtcNow;
        cart.ExpiresAt = DateTime.UtcNow.Add(CartExpiration);

        await SaveCartAsync(cart);

        _logger.LogInformation($"Added {quantity}x product {productId} to cart for user {userId}");

        return cart;
    }

    public async Task<ShoppingCart> UpdateItemQuantityAsync(string userId, Guid itemId, int quantity, string? sessionId = null)
    {
        var cart = await GetCartAsync(userId, sessionId);
        if (cart == null)
        {
            throw new InvalidOperationException("Cart not found");
        }

        var item = cart.Items.FirstOrDefault(i => i.ItemId == itemId);
        if (item == null)
        {
            throw new InvalidOperationException($"Item {itemId} not found in cart");
        }

        if (quantity <= 0)
        {
            cart.Items.Remove(item);
        }
        else
        {
            // Check stock
            var stockAvailable = await _catalogClient.CheckStockAvailabilityAsync(item.ProductId, quantity);
            if (!stockAvailable)
            {
                throw new InvalidOperationException($"Insufficient stock for product {item.ProductId}");
            }

            item.Quantity = quantity;
        }

        cart.UpdatedAt = DateTime.UtcNow;
        await SaveCartAsync(cart);

        _logger.LogInformation($"Updated item {itemId} quantity to {quantity} in cart for user {userId}");

        return cart;
    }

    public async Task<ShoppingCart> RemoveItemAsync(string userId, Guid itemId, string? sessionId = null)
    {
        var cart = await GetCartAsync(userId, sessionId);
        if (cart == null)
        {
            throw new InvalidOperationException("Cart not found");
        }

        var item = cart.Items.FirstOrDefault(i => i.ItemId == itemId);
        if (item != null)
        {
            cart.Items.Remove(item);
            cart.UpdatedAt = DateTime.UtcNow;
            await SaveCartAsync(cart);

            _logger.LogInformation($"Removed item {itemId} from cart for user {userId}");
        }

        return cart;
    }

    public async Task<bool> ClearCartAsync(string userId, string? sessionId = null)
    {
        var key = GetCartKey(userId, sessionId);
        await _cache.RemoveAsync(key);

        _logger.LogInformation($"Cleared cart for user {userId}");

        return true;
    }

    public async Task<ShoppingCart> MergeCartsAsync(string guestSessionId, string userId)
    {
        var guestCart = await GetCartAsync("", guestSessionId);
        var userCart = await GetCartAsync(userId);

        if (guestCart == null)
        {
            return userCart ?? new ShoppingCart { UserId = userId };
        }

        if (userCart == null)
        {
            userCart = new ShoppingCart
            {
                UserId = userId,
                CreatedAt = guestCart.CreatedAt
            };
        }

        // Merge items
        foreach (var guestItem in guestCart.Items)
        {
            var existingItem = userCart.Items.FirstOrDefault(i =>
                i.ProductId == guestItem.ProductId &&
                DictionariesEqual(i.Variant, guestItem.Variant));

            if (existingItem != null)
            {
                existingItem.Quantity += guestItem.Quantity;
            }
            else
            {
                userCart.Items.Add(guestItem);
            }
        }

        userCart.UpdatedAt = DateTime.UtcNow;
        userCart.ExpiresAt = DateTime.UtcNow.Add(CartExpiration);

        await SaveCartAsync(userCart);

        // Delete guest cart
        await _cache.RemoveAsync($"cart:guest:{guestSessionId}");

        _logger.LogInformation($"Merged guest cart {guestSessionId} into user cart {userId}");

        return userCart;
    }

    public async Task<CartTotals> GetCartTotalsAsync(string userId, string? sessionId = null, string shippingMethod = "standard")
    {
        var cart = await GetCartAsync(userId, sessionId);
        if (cart == null || !cart.Items.Any())
        {
            return new CartTotals();
        }

        return _pricingService.CalculateTotals(cart, shippingMethod);
    }

    private async Task SaveCartAsync(ShoppingCart cart)
    {
        var key = GetCartKey(cart.UserId, cart.SessionId);
        var cartJson = JsonConvert.SerializeObject(cart);

        var options = new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = CartExpiration
        };

        await _cache.SetStringAsync(key, cartJson, options);
    }

    private string GetCartKey(string userId, string? sessionId = null)
    {
        if (!string.IsNullOrEmpty(userId) && userId != "")
        {
            return $"cart:{userId}";
        }

        if (!string.IsNullOrEmpty(sessionId))
        {
            return $"cart:guest:{sessionId}";
        }

        throw new ArgumentException("Either userId or sessionId must be provided");
    }

    private bool DictionariesEqual(Dictionary<string, string> dict1, Dictionary<string, string> dict2)
    {
        if (dict1.Count != dict2.Count)
            return false;

        foreach (var kvp in dict1)
        {
            if (!dict2.TryGetValue(kvp.Key, out var value) || value != kvp.Value)
                return false;
        }

        return true;
    }
}
