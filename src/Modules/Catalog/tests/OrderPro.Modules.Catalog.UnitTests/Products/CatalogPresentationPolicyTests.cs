
using OrderPro.Modules.Catalog.Domain.Products;
namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class CatalogPresentationPolicyTests
{
    [Fact]
    public void AudienceMatches_requires_matching_customer_and_store_targets()
    {
        var customerTarget = Guid.NewGuid();
        var storeTarget = Guid.NewGuid();

        Assert.True(CatalogPresentationPolicy.AudienceMatches(
            new HashSet<Guid> { customerTarget },
            new HashSet<Guid> { storeTarget },
            new HashSet<Guid> { customerTarget },
            new HashSet<Guid> { storeTarget }));

        Assert.False(CatalogPresentationPolicy.AudienceMatches(
            new HashSet<Guid> { customerTarget },
            new HashSet<Guid> { storeTarget },
            new HashSet<Guid> { Guid.NewGuid() },
            new HashSet<Guid> { storeTarget }));
    }

    [Fact]
    public void OfferCanBeOrdered_rejects_wrong_branch_or_unavailable_stock()
    {
        Product product = CreateProduct(maximum: 10, packSize: 2);

        Assert.False(CatalogPresentationPolicy.OfferCanBeOrdered(product, 1, matchingBranch: false, hasAvailableStock: true));
        Assert.False(CatalogPresentationPolicy.OfferCanBeOrdered(product, 1, matchingBranch: true, hasAvailableStock: false));
    }

    [Fact]
    public void OfferCanBeOrdered_respects_vendor_minimum_pack_multiple_and_maximum()
    {
        Product product = CreateProduct(maximum: 10, packSize: 2);

        Assert.True(CatalogPresentationPolicy.OfferCanBeOrdered(product, 3, matchingBranch: true, hasAvailableStock: true));
        Assert.False(CatalogPresentationPolicy.OfferCanBeOrdered(product, 11, matchingBranch: true, hasAvailableStock: true));
    }

    [Fact]
    public void RankAvailableFirst_places_available_items_before_unavailable_items()
    {
        (string Name, bool Available, int Sort)[] rows =
        {
            (Name: "unavailable", Available: false, Sort: 1),
            (Name: "late", Available: true, Sort: 2),
            (Name: "early", Available: true, Sort: 1)
        };

        string[] ranked = [.. CatalogPresentationPolicy.RankAvailableFirst(rows, x => x.Available, x => x.Sort, 3).Select(x => x.Name)];

        Assert.Equal(["early", "late", "unavailable"], ranked);
    }

    private static Product CreateProduct(int maximum, int packSize) =>
        Product.Create(
            "Milk",
            "milk",
            "SKU-1",
            ProductUnit.Piece,
            1,
            maximum,
            packSize,
            0,
            10m,
            new DateTime(2026, 10, 1, 8, 0, 0, DateTimeKind.Utc)).Value;
}
