using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Carts;

/// <summary>
/// Loads catalog discount facts in sequential batches that respect the catalog 100-id contract.
/// </summary>
internal static class CatalogDiscountFactsBatch
{
    public static async Task<Result<IReadOnlyList<CatalogProductDiscountFacts>>> LoadAsync(
        ICatalogPromotionApi catalog,
        IReadOnlyList<Guid> productIds,
        Guid customerId,
        Guid storeId,
        Guid actorUserId,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0)
        {
            return await catalog.GetProductDiscountFactsManyAsync(
                ids,
                customerId,
                storeId,
                actorUserId,
                cancellationToken);
        }

        var loaded = new List<CatalogProductDiscountFacts>(ids.Length);
        foreach (Guid[] batch in ids.Chunk(CatalogProductDiscountFactsLimits.MaxProductIds))
        {
            cancellationToken.ThrowIfCancellationRequested();
            Result<IReadOnlyList<CatalogProductDiscountFacts>> facts = await catalog.GetProductDiscountFactsManyAsync(
                batch,
                customerId,
                storeId,
                actorUserId,
                cancellationToken);
            if (facts.IsFailure)
            {
                return facts;
            }

            loaded.AddRange(facts.Value);
        }

        return loaded;
    }
}
