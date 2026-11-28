
using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.TaxRates;
namespace OrderPro.Modules.Catalog.UnitTests.TaxRates;

public sealed class TaxRateTests
{
    [Fact]
    public void Percent_must_be_between_zero_and_one_hundred()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Assert.True(TaxRate.Create("VAT", -0.01m, false, now).IsFailure);
        Assert.True(TaxRate.Create("VAT", 100.01m, false, now).IsFailure);
        Assert.Equal(9m, TaxRate.Create("VAT", 9m, true, now).Value.Percent);
    }

    [Fact]
    public void Policy_prefers_product_rate_then_deepest_category_then_default()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        TaxRate productRate = TaxRate.Create("Product", 5m, false, now).Value;
        TaxRate categoryRate = TaxRate.Create("Category", 9m, false, now).Value;
        TaxRate defaultRate = TaxRate.Create("Default", 10m, true, now).Value;
        Category parent = Category.Create("Food", "food", null, now).Value;
        Category child = Category.Create("Dairy", "dairy", parent.Id, now).Value;
        Assert.True(child.Configure(parent.Id, new HashSet<Guid>(), null, 0, categoryRate.Id, true).IsSuccess);

        Product withProductTax = Product.Create("Milk", "milk", "SKU1", ProductUnit.Piece, 1, 0, 1, 0, 100m, now).Value;
        withProductTax.ReplaceCategoryMemberships([child.Id]);
        Assert.True(withProductTax.Configure(
            "Milk",
            "milk",
            "SKU1",
            null,
            null,
            productRate.Id,
            null,
            ProductUnit.Piece,
            1,
            0,
            1,
            0,
            100m,
            true,
            false,
            0,
            null,
            now).IsSuccess);

        var rates = new Dictionary<Guid, TaxRate>
        {
            [productRate.Id] = productRate,
            [categoryRate.Id] = categoryRate,
            [defaultRate.Id] = defaultRate
        };
        var categories = new Dictionary<Guid, Category>
        {
            [parent.Id] = parent,
            [child.Id] = child
        };

        Assert.Equal(5m, TaxPolicy.ResolvePercent(withProductTax, [child], categories, rates));

        Product withoutProductTax = Product.Create("Yogurt", "yogurt", "SKU2", ProductUnit.Piece, 1, 0, 1, 0, 100m, now).Value;
        Assert.Equal(9m, TaxPolicy.ResolvePercent(withoutProductTax, [child], categories, rates));
        Assert.Equal(10m, TaxPolicy.ResolvePercent(withoutProductTax, [], categories, rates));
        Assert.Equal(9m, TaxPolicy.CalculateLineTax(100m, 9m));
        Assert.Equal(0m, TaxPolicy.CalculateLineTax(0m, 9m));
        Assert.Equal(7_619_047.62m, TaxPolicy.NetFromGross(8_000_000m, 5m));
        Assert.Equal(8_000_000m, TaxPolicy.NetFromGross(8_000_000m, 0m));
    }
}
