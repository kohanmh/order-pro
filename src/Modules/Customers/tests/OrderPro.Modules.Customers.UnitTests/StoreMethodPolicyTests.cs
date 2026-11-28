



using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreMethodRestrictions;
namespace OrderPro.Modules.Customers.UnitTests;

public sealed class StoreMethodPolicyTests
{
    [Fact]
    public void DirectAndCategoryRestrictionsAreIntersected()
    {
        var store = Guid.NewGuid();
        var category = Guid.NewGuid();
        var shared = Guid.NewGuid();
        var directOnly = Guid.NewGuid();
        var categoryOnly = Guid.NewGuid();
        StoreMethodRestriction[] rows =
        [
            StoreMethodRestriction.Create(StoreMethodScope.Store, store, StoreMethodKind.Payment, shared),
            StoreMethodRestriction.Create(StoreMethodScope.Store, store, StoreMethodKind.Payment, directOnly),
            StoreMethodRestriction.Create(StoreMethodScope.StoreCategory, category, StoreMethodKind.Payment, shared),
            StoreMethodRestriction.Create(StoreMethodScope.StoreCategory, category, StoreMethodKind.Payment, categoryOnly)
        ];

        Guid[]? result = StoreMethodPolicy.Resolve(rows, store, [category], StoreMethodKind.Payment);
        Assert.NotNull(result);
        Assert.Equal([shared], result);
    }

    [Fact]
    public void AnyUnrestrictedCategoryMakesCategoryLayerOpen()
    {
        var store = Guid.NewGuid();
        var restrictedCategory = Guid.NewGuid();
        var openCategory = Guid.NewGuid();
        var allowed = Guid.NewGuid();
        StoreMethodRestriction[] rows =
        [
            StoreMethodRestriction.Create(StoreMethodScope.StoreCategory, restrictedCategory, StoreMethodKind.Delivery, Guid.NewGuid()),
            StoreMethodRestriction.Create(StoreMethodScope.Store, store, StoreMethodKind.Delivery, allowed)
        ];

        Guid[]? result = StoreMethodPolicy.Resolve(rows, store, [restrictedCategory, openCategory], StoreMethodKind.Delivery);
        Assert.NotNull(result);
        Assert.Equal([allowed], result);
    }

    [Fact]
    public void NoRowsMeansUnrestricted() =>
        Assert.Null(StoreMethodPolicy.Resolve([], Guid.NewGuid(), [], StoreMethodKind.Payment));
}
