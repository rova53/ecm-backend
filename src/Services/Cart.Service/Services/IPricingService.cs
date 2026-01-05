using Cart.Service.Models;

namespace Cart.Service.Services;

public interface IPricingService
{
    CartTotals CalculateTotals(ShoppingCart cart, string shippingMethod = "standard");
}
