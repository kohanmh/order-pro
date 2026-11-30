using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class CatalogCandidateIntersectionTests
{
    [Fact]
    public void Count_is_all_eligible_catalog_products_before_pagination()
    {
        Guid[] candidates = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        Guid[] eligible = [candidates[0], candidates[1], candidates[1], candidates[2], Guid.NewGuid()];

        Guid[] matched = CatalogCandidateIntersection.Apply(candidates, eligible);

        Assert.Equal([candidates[0], candidates[1], candidates[2]], matched);
        Assert.Equal(3, matched.Length);
        Assert.Equal(2, matched.Take(2).Count());
        Assert.Single(matched.Skip(2).Take(2));
        Assert.Empty(matched.Skip(4));
    }

    [Fact]
    public void Empty_category_or_store_scope_has_zero_matches()
    {
        var productId = Guid.NewGuid();

        Assert.Empty(CatalogCandidateIntersection.Apply([], [productId]));
        Assert.Empty(CatalogCandidateIntersection.Apply([productId], []));
    }
}
