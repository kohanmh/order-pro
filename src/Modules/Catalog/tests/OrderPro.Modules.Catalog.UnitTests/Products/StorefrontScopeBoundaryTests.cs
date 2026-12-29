using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Catalog.Application.Products.Queries;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Infrastructure.Products;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class StorefrontScopeBoundaryTests
{
    [Fact]
    public async Task Audience_is_read_once_and_requires_both_restricted_dimensions()
    {
        var customer = Guid.NewGuid();
        var store = Guid.NewGuid();
        var allowed = Guid.NewGuid();
        var denied = Guid.NewGuid();
        var unrestricted = Guid.NewGuid();
        Guid[] ids = [denied, unrestricted, allowed, allowed];
        CancellationToken token = TestContext.Current.CancellationToken;
        int calls = 0;
        var repository = new ThrowingProductCards(loadAudience: (requested, actualToken) =>
        {
            calls++;
            Assert.Equal(ids, requested);
            Assert.Equal(token, actualToken);
            return Task.FromResult<IReadOnlyList<AudienceProductRow>>(
            [
                new(denied, "CustomerCategory", customer),
                new(denied, "StoreCategory", Guid.NewGuid()),
                new(allowed, "CustomerCategory", customer),
                new(allowed, "StoreCategory", store)
            ]);
        });

        Guid[] result = await CatalogStorefrontScope.FilterAllowedIdsAsync(
            repository, ids, new CatalogStorefrontContext(Guid.NewGuid(), Guid.NewGuid(), [customer], [store]), token);

        Assert.Equal([unrestricted, allowed, allowed], result);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task Missing_scope_or_products_skips_the_audience_repository()
    {
        var repository = new ThrowingProductCards();
        Guid[] ids = [Guid.NewGuid()];
        CancellationToken token = TestContext.Current.CancellationToken;

        Assert.Equal(ids, await CatalogStorefrontScope.FilterAllowedIdsAsync(repository, ids, null, token));
        Assert.Empty(await CatalogStorefrontScope.FilterAllowedIdsAsync(
            repository, [], new CatalogStorefrontContext(Guid.NewGuid(), Guid.NewGuid(), [], []), token));
    }

    [Fact]
    public async Task Failed_audience_read_propagates()
    {
        var failure = new InvalidOperationException("Audience read failed.");
        var repository = new ThrowingProductCards(loadAudience: (_, _) => throw failure);
        var scope = new CatalogStorefrontContext(Guid.NewGuid(), Guid.NewGuid(), [], []);

        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CatalogStorefrontScope.FilterAllowedIdsAsync(repository, [Guid.NewGuid()], scope, TestContext.Current.CancellationToken)));
    }

    [Fact]
    public void Moved_predicates_keep_schema_and_active_category_and_audience_conditions()
    {
        string sql = $"SELECT p.Id FROM [catalog].Products AS p WHERE {StorefrontScopeSql.HasActiveCategorySql} {StorefrontScopeSql.AudienceSql}";
        ReadOnlySqlValidator.Validate(sql, "catalog");
        Assert.Contains("activeCategory.IsActive = 1", sql, StringComparison.Ordinal);
        Assert.Contains("activeLink.ProductId = p.Id", sql, StringComparison.Ordinal);
        Assert.Contains("par.AudienceId IN @CustomerCategoryIds", sql, StringComparison.Ordinal);
        Assert.Contains("par.AudienceId IN @StoreCategoryIds", sql, StringComparison.Ordinal);
        Assert.Contains("@ApplyAudience = 0", sql, StringComparison.Ordinal);
    }
}
