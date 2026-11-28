
using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.TaxRates;
namespace OrderPro.Modules.Catalog.UnitTests.TaxRates;

public sealed class TaxPolicyTests
{
    private static readonly DateTime Now = new(2026, 10, 1, 8, 0, 0, DateTimeKind.Utc);

    private static readonly TaxRateCandidate ProductRate = Rate("Product", 5m);
    private static readonly TaxRateCandidate ParentRate = Rate("Parent", 7m);
    private static readonly TaxRateCandidate ChildRate = Rate("Child", 9m);
    private static readonly TaxRateCandidate DefaultRate = Rate("Default", 10m, isDefault: true);

    private static readonly TaxCategoryNode Parent = new(Guid.NewGuid(), "Food", null, ParentRate.Id, true);
    private static readonly TaxCategoryNode Child = new(Guid.NewGuid(), "Dairy", Parent.Id, ChildRate.Id, true);

    [Fact]
    public void Resolve_uses_active_product_rate_first()
    {
        EffectiveTaxRate? result = TaxPolicy.Resolve(ProductRate.Id, [Child.Id], Categories(Parent, Child), Rates());

        Assert.NotNull(result);
        Assert.Equal(TaxRateSource.Product, result.Source);
        Assert.Equal(ProductRate.Id, result.Rate.Id);
        Assert.Null(result.Category);
    }

    [Fact]
    public void Resolve_falls_back_to_category_when_product_rate_is_inactive()
    {
        TaxRateCandidate inactiveProductRate = ProductRate with { IsActive = false };

        EffectiveTaxRate? result = TaxPolicy.Resolve(
            inactiveProductRate.Id,
            [Child.Id],
            Categories(Parent, Child),
            Rates(inactiveProductRate, ParentRate, ChildRate, DefaultRate));

        Assert.NotNull(result);
        Assert.Equal(TaxRateSource.Category, result.Source);
        Assert.Equal(ChildRate.Id, result.Rate.Id);
        Assert.Equal(Child.Id, result.Category!.Id);
    }

    [Fact]
    public void Resolve_uses_deepest_category_rate()
    {
        EffectiveTaxRate? result = TaxPolicy.Resolve(null, [Child.Id], Categories(Parent, Child), Rates());

        Assert.NotNull(result);
        Assert.Equal(TaxRateSource.Category, result.Source);
        Assert.Equal(9m, result.Rate.Percent);
        Assert.Equal("Dairy", result.Category!.Name);
    }

    [Fact]
    public void Resolve_falls_back_to_ancestor_when_category_rate_is_inactive()
    {
        TaxRateCandidate inactiveChildRate = ChildRate with { IsActive = false };

        EffectiveTaxRate? result = TaxPolicy.Resolve(
            null,
            [Child.Id],
            Categories(Parent, Child),
            Rates(ProductRate, ParentRate, inactiveChildRate, DefaultRate));

        Assert.NotNull(result);
        Assert.Equal(TaxRateSource.Category, result.Source);
        Assert.Equal(ParentRate.Id, result.Rate.Id);
        Assert.Equal(Parent.Id, result.Category!.Id);
    }

    [Fact]
    public void Resolve_breaks_equal_depth_ties_by_category_name()
    {
        TaxCategoryNode beverages = new(Guid.NewGuid(), "Beverages", Parent.Id, ProductRate.Id, true);

        EffectiveTaxRate? result = TaxPolicy.Resolve(
            null,
            [Child.Id, beverages.Id],
            Categories(Parent, Child, beverages),
            Rates());

        Assert.NotNull(result);
        Assert.Equal(beverages.Id, result.Category!.Id);
    }

    [Fact]
    public void Resolve_skips_inactive_assigned_category()
    {
        TaxCategoryNode inactiveChild = Child with { IsActive = false };

        EffectiveTaxRate? result = TaxPolicy.Resolve(null, [inactiveChild.Id], Categories(Parent, inactiveChild), Rates());

        Assert.NotNull(result);
        Assert.Equal(TaxRateSource.Default, result.Source);
    }

    [Fact]
    public void Resolve_uses_active_default_rate_when_nothing_else_applies()
    {
        EffectiveTaxRate? result = TaxPolicy.Resolve(null, [], Categories(Parent, Child), Rates());

        Assert.NotNull(result);
        Assert.Equal(TaxRateSource.Default, result.Source);
        Assert.Equal(DefaultRate.Id, result.Rate.Id);
        Assert.Null(result.Category);
    }

    [Fact]
    public void Resolve_returns_null_when_no_active_rate_exists()
    {
        TaxRateCandidate inactiveDefault = DefaultRate with { IsActive = false };

        EffectiveTaxRate? result = TaxPolicy.Resolve(
            ProductRate.Id,
            [Child.Id],
            Categories(Parent, Child),
            Rates(ProductRate with { IsActive = false }, inactiveDefault));

        Assert.Null(result);
    }

    private static TaxRateCandidate Rate(string name, decimal percent, bool isDefault = false) =>
        new(Guid.NewGuid(), name, percent, isDefault, true, Now);

    private static Dictionary<Guid, TaxCategoryNode> Categories(params TaxCategoryNode[] nodes) =>
        nodes.ToDictionary(x => x.Id);

    private static Dictionary<Guid, TaxRateCandidate> Rates(params TaxRateCandidate[] rates) =>
        rates.Length == 0
            ? new[] { ProductRate, ParentRate, ChildRate, DefaultRate }.ToDictionary(x => x.Id)
            : rates.ToDictionary(x => x.Id);
}
