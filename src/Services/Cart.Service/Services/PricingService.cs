using Cart.Service.Models;

namespace Cart.Service.Services;

public class PricingService : IPricingService
{
    private const decimal FREE_SHIPPING_THRESHOLD = 50m;
    private const decimal STANDARD_SHIPPING_COST = 5m;
    private const decimal EXPRESS_SHIPPING_COST = 15m;
    private const decimal TAX_RATE = 0.20m; // 20% TVA France

    public CartTotals CalculateTotals(ShoppingCart cart, string shippingMethod = "standard")
    {
        var subtotal = cart.Items.Sum(item => item.Subtotal);

        // Calculate shipping cost
        var shippingCost = CalculateShippingCost(subtotal, shippingMethod);

        // Calculate tax (on subtotal + shipping)
        var taxAmount = (subtotal + shippingCost) * TAX_RATE;

        // Calculate discount (can be extended with promo codes)
        var discountAmount = 0m;

        // Calculate total
        var total = subtotal + shippingCost + taxAmount - discountAmount;

        return new CartTotals
        {
            Subtotal = Math.Round(subtotal, 2),
            ShippingCost = Math.Round(shippingCost, 2),
            TaxAmount = Math.Round(taxAmount, 2),
            DiscountAmount = Math.Round(discountAmount, 2),
            Total = Math.Round(total, 2)
        };
    }

    private decimal CalculateShippingCost(decimal subtotal, string shippingMethod)
    {
        // Free shipping if subtotal > 50€
        if (subtotal >= FREE_SHIPPING_THRESHOLD)
            return 0m;

        return shippingMethod.ToLower() switch
        {
            "express" => EXPRESS_SHIPPING_COST,
            "standard" => STANDARD_SHIPPING_COST,
            _ => STANDARD_SHIPPING_COST
        };
    }
}
