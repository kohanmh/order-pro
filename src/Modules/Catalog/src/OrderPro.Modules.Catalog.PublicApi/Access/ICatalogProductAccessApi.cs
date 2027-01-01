using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.PublicApi;

public interface ICatalogProductAccessApi
{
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

    Task<Result<IReadOnlyList<Guid>>> FilterStorefrontCandidateIdsResultAsync(
        CatalogStorefrontCandidateFilterRequest request,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<IReadOnlyList<Guid>>(
            Error.Problem("Catalog.StorefrontCandidatesUnavailable", "فهرست کالاهای مجاز فروشگاه در دسترس نیست.")));
}
