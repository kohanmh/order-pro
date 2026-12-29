using OrderPro.Modules.Catalog.Application.Products.Queries;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

internal sealed class ThrowingProductCards(
    Func<CancellationToken, Task<IReadOnlyList<CategoryTreeRow>>>? loadCategoryTree = null,
    Func<IReadOnlyList<Guid>, CancellationToken, Task<IReadOnlyList<AudienceProductRow>>>? loadAudience = null)
    : IProductCardQueryRepository
{
    public Task<IReadOnlyList<ProductCardRow>> LoadActiveByIdsAsync(
        IReadOnlyCollection<Guid> ids, bool compactForByIds = false,
        bool requireActiveCategory = true, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("catalog-read");

    public Task<ProductCardReadData> LoadCardDataAsync(Guid userId, Guid[] ids, Guid[] brandIds,
        bool compactForByIds, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("catalog-read");

    public Task<IReadOnlyList<AudienceProductRow>> LoadAudienceAsync(IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken) =>
        loadAudience is null
            ? throw new InvalidOperationException("catalog-read")
            : loadAudience(productIds, cancellationToken);

    public Task<IReadOnlyList<ProductCardRow>> FindByBarcodeAsync(string key, string sku, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("catalog-read");

    public Task<IReadOnlyList<Guid>> LoadAssignedCategoryIdsAsync(Guid productId, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("catalog-read");

    public Task<IReadOnlyList<ProductCardRow>> LoadSubstituteCandidatesAsync(
        Guid productId, Guid? brandId, IReadOnlyList<Guid> categoryIds, Guid[] storeProductIds,
        CatalogStorefrontContext? scope, int offset, int limit, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("catalog-read");

    public Task<IReadOnlyList<CategoryTreeRow>> LoadCategoryTreeAsync(CancellationToken cancellationToken) =>
        loadCategoryTree is null
            ? throw new InvalidOperationException("catalog-read")
            : loadCategoryTree(cancellationToken);
}
