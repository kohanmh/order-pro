using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.PublicApi;

public interface ICatalogApi
{
    Task<Result<IReadOnlyList<Guid>>> GetPromotionStoreProductIdsAsync(
        Guid customerId,
        Guid storeId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<IReadOnlyList<Guid>>(
            Error.Problem("Catalog.PromotionStoreProductsUnavailable", "Promotion store product scope is not available.")));
    Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
        Guid productId,
        Guid customerId,
        Guid storeId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<CatalogProductDiscountFacts>>> GetProductDiscountFactsManyAsync(
        IReadOnlyList<Guid> productIds,
        Guid customerId,
        Guid storeId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        GetProductDiscountFactsManyDefaultAsync(this, productIds, customerId, storeId, userId, cancellationToken);

    /// <summary>
    /// Bulk lightweight scope check: ids that exist, are active, and are
    /// category-permitted for the user. Never fails for one ineligible product.
    /// </summary>
    Task<Result<IReadOnlyList<Guid>>> GetPermittedProductIdsAsync(
        IReadOnlyList<Guid> productIds,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<IReadOnlyList<Guid>>(
            Error.Problem("Catalog.PermittedProductIdsUnavailable", "Permitted product scope is not available.")));

    Task<Result<IReadOnlyList<Guid>>> GetPromotionCategoryProductIdsAsync(
        IReadOnlyList<Guid> categoryIds,
        Guid customerId,
        Guid storeId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<IReadOnlyList<Guid>>(
            Error.Problem("Catalog.PromotionCategoryUnavailable", "Promotion category scope is not available.")));

    Task<Result<IReadOnlyList<Guid>>> GetPromotionScopedProductIdsAsync(
        IReadOnlyList<Guid> productIds,
        Guid customerId,
        Guid storeId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<IReadOnlyList<Guid>>(
            Error.Problem("Catalog.PromotionProductScopeUnavailable", "Promotion product scope is not available.")));

    private static async Task<Result<IReadOnlyList<CatalogProductDiscountFacts>>> GetProductDiscountFactsManyDefaultAsync(
        ICatalogApi catalog,
        IReadOnlyList<Guid> productIds,
        Guid customerId,
        Guid storeId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var facts = new List<CatalogProductDiscountFacts>(productIds.Count);
        foreach (Guid productId in productIds.Distinct())
        {
            Result<CatalogProductDiscountFacts> one = await catalog.GetProductDiscountFactsAsync(
                productId,
                customerId,
                storeId,
                userId,
                cancellationToken);
            if (one.IsFailure)
            {
                return Result.Failure<IReadOnlyList<CatalogProductDiscountFacts>>(one.Error);
            }

            facts.Add(one.Value);
        }

        return facts;
    }

    Task<ImportCatalogProductsResponse> ImportProductsAsync(
        ImportCatalogProductsRequest request,
        CancellationToken cancellationToken = default);

    Task<ImportCatalogBrandsResponse> ImportBrandsAsync(
        ImportCatalogBrandsRequest request,
        CancellationToken cancellationToken = default);

    Task<ImportCatalogCategoriesResponse> ImportCategoriesAsync(
        ImportCatalogCategoriesRequest request,
        CancellationToken cancellationToken = default);

    Task<ImportCatalogProductCategoriesResponse> ImportProductCategoriesAsync(
        ImportCatalogProductCategoriesRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default);

    async Task<Result<IReadOnlyList<CatalogProductLookupItem>>> LookupProductsResultAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default) =>
        Result.Success(await LookupProductsAsync(productIds, cancellationToken));

    Task<Result<IReadOnlyList<CatalogProductLookupItem>>> LookupActiveOwnedProductsAsync(
        IReadOnlyCollection<Guid> vendorIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<IReadOnlyList<CatalogProductLookupItem>>(
            Error.Problem("Catalog.OwnedProductsUnavailable", "مالکیت محصولات قابل تعیین نیست.")));

    Task<IReadOnlyList<CatalogProductDisplayLookup>> LookupProductDisplaysAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<CatalogProductDisplayLookup>>([]);

    Task<IReadOnlyList<Guid>> SearchProductIdsAsync(
        string searchTerm,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

    Task<IReadOnlyList<Guid>> SearchProductIdsAsync(
        string searchTerm,
        bool includeInactive,
        CancellationToken cancellationToken = default) =>
        SearchProductIdsAsync(searchTerm, cancellationToken);

    /// <summary>
    /// Filters candidate product ids by brand/vendor/category and returns a
    /// stock-first global order (optional price sort) for the full set.
    /// Default implementation returns the input order unchanged.
    /// </summary>
    Task<IReadOnlyList<Guid>> FilterStorefrontCandidateIdsAsync(
        CatalogStorefrontCandidateFilterRequest request,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(
            request.ProductIds is null ? [] : [.. request.ProductIds.Where(id => id != Guid.Empty).Distinct()]);

    /// <summary>
    /// Same candidate filter as <see cref="FilterStorefrontCandidateIdsAsync"/>,
    /// with dependency failure distinct from an empty eligible set.
    /// </summary>
    Task<Result<IReadOnlyList<Guid>>> FilterStorefrontCandidateIdsResultAsync(
        CatalogStorefrontCandidateFilterRequest request,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<IReadOnlyList<Guid>>(
            Error.Problem("Catalog.StorefrontCandidatesUnavailable", "فهرست کالاهای مجاز فروشگاه در دسترس نیست.")));
}
