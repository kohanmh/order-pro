using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;

namespace OrderPro.Modules.Catalog.Application.Products.Queries;

internal interface IProductCardQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<ProductCardRow>> LoadActiveByIdsAsync(
        IReadOnlyCollection<Guid> ids, bool compactForByIds = false,
        bool requireActiveCategory = true, CancellationToken cancellationToken = default);

    Task<ProductCardReadData> LoadCardDataAsync(Guid userId, Guid[] ids, Guid[] brandIds,
        bool compactForByIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<AudienceProductRow>> LoadAudienceAsync(IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ProductCardRow>> FindByBarcodeAsync(string key, string sku, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> LoadAssignedCategoryIdsAsync(Guid productId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ProductCardRow>> LoadSubstituteCandidatesAsync(
        Guid productId, Guid? brandId, IReadOnlyList<Guid> categoryIds, Guid[] storeProductIds,
        CatalogStorefrontContext? scope, int offset, int limit, CancellationToken cancellationToken);

    Task<IReadOnlyList<CategoryTreeRow>> LoadCategoryTreeAsync(CancellationToken cancellationToken);
}

internal sealed record ProductCardReadData(
    Dictionary<Guid, BrandCardRow> Brands,
    IReadOnlyList<ProductCategoryRow> Links,
    IReadOnlyList<CategoryCardRow> Categories,
    Dictionary<Guid, TaxRateCandidate> TaxRates,
    IReadOnlyList<ImageCardRow> Images,
    HashSet<Guid> Wished);

internal sealed record AudienceProductRow(Guid ProductId, string Kind, Guid AudienceId);
