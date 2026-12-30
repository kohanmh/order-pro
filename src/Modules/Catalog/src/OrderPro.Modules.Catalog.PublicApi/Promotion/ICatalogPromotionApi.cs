using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.PublicApi;

public interface ICatalogPromotionApi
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
        ICatalogPromotionApi catalog,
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
}
