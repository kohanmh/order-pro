using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCarts;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class CartListItemResponseTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void List_projection_preserves_actual_pricing_completion(bool complete)
    {
        var cart = new CartResponse(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), [],
            100, 0, 100, "IRR", "version", false, [],
            PricingComplete: complete);

        var listed = CartListItemResponse.From(cart);

        Assert.Equal(complete, listed.PricingComplete);
        Assert.Equal(cart.TotalMinorUnits, listed.TotalMinorUnits);
        Assert.Equal(cart.RowVersion, listed.RowVersion);
    }
}
