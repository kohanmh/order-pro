using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Catalog.Application.Products.Queries;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using static OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts.GetProductsQueryHandler;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;

internal interface IProductListingQueryRepository : IQueryRepository
{
    Task<(SectionRow? Section, IReadOnlyList<RestrictionRow> Restrictions)> LoadSectionAsync(
        Guid sectionId, DateTime now, CancellationToken cancellationToken);
    Task<Guid[]> LoadCuratedSectionIdsAsync(Guid sectionId, CancellationToken cancellationToken);
    Task<Guid[]> LoadSectionCategoryProductIdsAsync(Guid[] ids, CancellationToken cancellationToken);
    Task<Guid[]> LoadCandidateIdsAsync(ProductListingFilter filter, CancellationToken cancellationToken,
        bool optimizeCategory = false);
    Task<int> CountAsync(ProductListingFilter filter, CancellationToken cancellationToken);
    Task<IReadOnlyList<GetProductsRow>> LoadPageAsync(ProductListingFilter filter, CancellationToken cancellationToken);
    Task<IReadOnlyList<StorefrontOrderRow>> LoadRankingRowsAsync(
        ProductListingFilter filter, bool verifiedIds, CancellationToken cancellationToken);
    Task<IReadOnlyList<GetProductsRow>> LoadRankedPageAsync(
        ProductListingFilter filter, bool verifiedIds, CancellationToken cancellationToken);
    Task<IReadOnlyList<GetProductsRow>> LoadActiveByIdsAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);
    Task<ProductCardReadData> LoadListingCardsAsync(Guid userId, Guid[] ids, Guid[] brandIds,
        CancellationToken cancellationToken);
}

internal sealed record ProductListingFilter(
    string Normalized,
    string RawTerm,
    Guid[]? CategoryIds,
    Guid[] BrandIds,
    Guid[] VendorIds,
    IReadOnlySet<Guid>? VisitorProductIds,
    Guid[]? SectionProductIds,
    bool SortByPrice,
    bool SortPriceDescending,
    int Offset,
    int PageSize,
    CatalogStorefrontContext? Storefront,
    Guid[]? StoreProductIds = null,
    Guid[]? DiscountedIds = null, bool RequiresCurrentScope = false);
