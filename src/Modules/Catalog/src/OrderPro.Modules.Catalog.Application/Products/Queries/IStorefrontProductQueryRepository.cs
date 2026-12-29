using OrderPro.Modules.Catalog.Application.Products.Queries.GetPromotionCategoryProductIds;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using static OrderPro.Modules.Catalog.Application.Products.Queries.GetRelatedProductIds.GetRelatedProductIdsQueryHandler;
using static OrderPro.Modules.Catalog.Application.Products.Queries.FilterStorefrontCandidateIds.FilterStorefrontCandidateIdsQueryHandler;

namespace OrderPro.Modules.Catalog.Application.Products.Queries;

internal interface IStorefrontProductQueryRepository : IQueryRepository
{
    Task<(ProductBrandRow? Product, IReadOnlyList<CategoryLink> Links, IReadOnlyList<CategoryNode> Categories)>
        GetRelatedProductSourceAsync(Guid productId, CancellationToken cancellationToken);

    Task<CandidateRow[]> GetRelatedProductCandidatesAsync(
        Guid productId, Guid[] referenceCategoryIds, CatalogStorefrontContext scope, CancellationToken cancellationToken);

    Task<Guid[]> GetPromotionStoreProductIdsAsync(CatalogStorefrontContext scope, CancellationToken cancellationToken);

    Task<IReadOnlyList<StorefrontCandidateRow>> GetStorefrontCandidatesAsync(Guid[] requested, CancellationToken cancellationToken);

    Task<HashSet<Guid>> GetMatchingStorefrontCategoriesAsync(Guid[] requested, Guid[] categoryIds, CancellationToken cancellationToken);

    Task<HashSet<Guid>> GetActiveStorefrontBrandsAsync(Guid[] brandIds, CancellationToken cancellationToken);

    Task<List<Guid>> LoadPromotionCandidatesAsync(Guid[] categories, Guid[] productIds,
        CatalogStorefrontContext scope, CancellationToken cancellationToken);

    Task<IReadOnlyList<GetPromotionCategoryProductIdsQueryHandler.CategoryLink>> LoadPromotionCategoryLinksAsync(
        Guid[] ids, CancellationToken cancellationToken);
}
