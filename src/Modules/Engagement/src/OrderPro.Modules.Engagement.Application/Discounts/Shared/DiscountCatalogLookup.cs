using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Shared;

/// <summary>
/// Loads Catalog product rows once for a single discount command.
/// The snapshot stays on that request; it is not cached across operations.
/// </summary>
internal static class DiscountCatalogLookup
{
    internal const int BatchSize = 500;

    public static async Task<Result<DiscountCatalogProducts>> LoadAsync(
        ICatalogProductDirectoryApi catalogApi,
        IReadOnlyList<Guid> eligibleProductIds,
        IReadOnlyList<Guid>? giftProductIds,
        IReadOnlyList<Guid>? cartonTierProductIds,
        CancellationToken cancellationToken)
    {
        Guid[] eligible = [.. eligibleProductIds.Where(id => id != Guid.Empty).Distinct()];
        Guid[] gifts = [.. (giftProductIds ?? []).Where(id => id != Guid.Empty).Distinct()];
        Guid[] carton = [.. (cartonTierProductIds ?? []).Where(id => id != Guid.Empty).Distinct()];
        Guid[] allProductIds = [.. eligible.Concat(gifts).Distinct()];

        var products = new Dictionary<Guid, CatalogProductLookupItem>();
        foreach (Guid[] batch in allProductIds.Chunk(BatchSize))
        {
            IReadOnlyList<CatalogProductLookupItem> lookedUp =
                await catalogApi.LookupProductsAsync(batch, cancellationToken);
            if (lookedUp is null)
            {
                return Result.Failure<DiscountCatalogProducts>(DiscountErrors.ProductMissingFromCatalog);
            }

            HashSet<Guid> requested = [.. batch];
            foreach (CatalogProductLookupItem item in lookedUp)
            {
                if (item.Id == Guid.Empty || !requested.Contains(item.Id))
                {
                    continue;
                }

                products.TryAdd(item.Id, item);
            }
        }

        return Result.Success(
            new DiscountCatalogProducts(eligible, gifts, carton, products));
    }
}
