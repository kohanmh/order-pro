using OrderPro.Modules.Engagement.Application.Discounts.Shared;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class DiscountProductRequirementInputsTests
{
    [Fact]
    public void Resolve_uses_product_ids_when_requirements_are_empty()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        IReadOnlyList<DiscountProductRequirementInput> result =
            DiscountProductRequirementInputs.Resolve([first, second], []);

        Assert.Collection(
            result,
            item =>
            {
                Assert.Equal(first, item.ProductId);
                Assert.Equal(0, item.Quantity);
            },
            item =>
            {
                Assert.Equal(second, item.ProductId);
                Assert.Equal(0, item.Quantity);
            });
    }

    [Fact]
    public void Resolve_keeps_non_empty_per_product_requirements()
    {
        var productId = Guid.NewGuid();
        var requirement = new DiscountProductRequirementInput(productId, 3);

        IReadOnlyList<DiscountProductRequirementInput> result =
            DiscountProductRequirementInputs.Resolve([Guid.NewGuid()], [requirement]);

        DiscountProductRequirementInput item = Assert.Single(result);
        Assert.Equal(productId, item.ProductId);
        Assert.Equal(3, item.Quantity);
    }
}
