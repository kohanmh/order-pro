using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class DiscountSuggestionIdentityTests
{
    [Fact]
    public void Same_cart_branch_and_actions_rebuild_the_same_suggestion_id()
    {
        var cartId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var branchId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var discountId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var first = Guid.Parse("44444444-4444-4444-4444-444444444444");
        var second = Guid.Parse("55555555-5555-5555-5555-555555555555");

        Guid left = DiscountSuggestionIdentity.Create(
            cartId,
            "AQID",
            branchId,
            discountId,
            "next_tier",
            [(second, 4), (first, 2)]);
        Guid right = DiscountSuggestionIdentity.Create(
            cartId,
            "AQID",
            branchId,
            discountId,
            "next_tier",
            [(first, 2), (second, 4)]);

        Assert.Equal(left, right);
        Assert.NotEqual(
            left,
            DiscountSuggestionIdentity.Create(
                cartId,
                "AQIE",
                branchId,
                discountId,
                "next_tier",
                [(first, 2), (second, 4)]));
    }
}
