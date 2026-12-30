using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Assistant.Application.Catalog;

/// <summary>
/// Maps <see cref="ICatalogQueryApi"/> into assistant catalog DTOs used by tools and pricing merge.
/// </summary>
internal static class AssistantCatalogQueries
{
    private const int PackagingBatchSize = 100;

    internal static async Task<Result<IReadOnlyList<AssistantProductHit>>> SearchAsync(
        ICatalogQueryApi catalog,
        string query,
        int limit,
        CancellationToken cancellationToken)
    {
        int take = Math.Clamp(limit, 1, 48);
        IReadOnlyList<Guid> ids = await catalog.SearchProductIdsAsync(
            query ?? string.Empty,
            cancellationToken);
        Guid[] selected = [.. ids.Where(id => id != Guid.Empty).Distinct().Take(take)];
        if (selected.Length == 0)
        {
            return Result.Success<IReadOnlyList<AssistantProductHit>>([]);
        }

        IReadOnlyList<CatalogProductLookupItem> lookups =
            await catalog.LookupProductsAsync(selected, cancellationToken);
        var byId = lookups.ToDictionary(item => item.Id);
        var hits = new List<AssistantProductHit>(selected.Length);
        foreach (Guid id in selected)
        {
            if (!byId.TryGetValue(id, out CatalogProductLookupItem? item) || !item.IsActive)
            {
                continue;
            }

            hits.Add(new AssistantProductHit(
                item.Id,
                item.Name,
                Brand: null,
                Price: item.BasePrice,
                InStock: true,
                IsActive: item.IsActive,
                DiscountPercent: item.DiscountPercent == 0m ? null : item.DiscountPercent,
                TaxPercent: item.TaxPercent));
        }

        return Result.Success<IReadOnlyList<AssistantProductHit>>(hits);
    }

    internal static async Task<Result<IReadOnlyDictionary<Guid, AssistantProductPackaging>>> GetPackagingAsync(
        ICatalogQueryApi catalog,
        Guid customerId,
        Guid storeId,
        Guid userId,
        IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0)
        {
            return Result.Success<IReadOnlyDictionary<Guid, AssistantProductPackaging>>(
                new Dictionary<Guid, AssistantProductPackaging>());
        }

        var map = new Dictionary<Guid, AssistantProductPackaging>();
        AssistantRequestCache? cache = AssistantRequestCache.Current;
        var missing = new List<Guid>(ids.Length);
        foreach (Guid id in ids)
        {
            if (cache is not null
                && cache.TryGetPackaging(id, out AssistantProductPackaging? cached)
                && cached is not null)
            {
                map[id] = cached;
                continue;
            }

            missing.Add(id);
        }

        Error? lastFailure = null;
        for (int offset = 0; offset < missing.Count; offset += PackagingBatchSize)
        {
            Guid[] batch = missing.Skip(offset).Take(PackagingBatchSize).ToArray();
            cache?.IncrementPackagingCalls();
            Result<IReadOnlyList<CatalogProductDiscountFacts>> facts =
                await catalog.GetProductDiscountFactsManyAsync(
                    batch,
                    customerId,
                    storeId,
                    userId,
                    cancellationToken);
            if (facts.IsSuccess)
            {
                foreach (CatalogProductDiscountFacts item in facts.Value)
                {
                    AssistantProductPackaging packaging = ToPackaging(
                        item.ProductId,
                        item.ProductName,
                        item.PiecesPerCarton,
                        item.PackSize,
                        item.MinOrderQuantity,
                        item.MaxOrderQuantity);
                    map[item.ProductId] = packaging;
                    cache?.RememberPackaging(packaging);
                }

                continue;
            }

            lastFailure = facts.Error;
            IReadOnlyList<CatalogProductLookupItem> lookups =
                await catalog.LookupProductsAsync(batch, cancellationToken);
            foreach (CatalogProductLookupItem item in lookups)
            {
                AssistantProductPackaging packaging = ToPackaging(
                    item.Id,
                    item.Name,
                    item.PiecesPerCarton,
                    item.PackSize,
                    item.MinOrderQuantity,
                    item.MaxOrderQuantity);
                map[item.Id] = packaging;
                cache?.RememberPackaging(packaging);
            }
        }

        if (map.Count == 0 && lastFailure is not null)
        {
            return Result.Failure<IReadOnlyDictionary<Guid, AssistantProductPackaging>>(lastFailure);
        }

        return Result.Success<IReadOnlyDictionary<Guid, AssistantProductPackaging>>(map);
    }

    /// <summary>
    /// Maps Catalog packaging facts. Catalog PublicApi currently exposes PackSize + PiecesPerCarton only.
    /// PiecesPerBox / PiecesPerPackage stay 0 until Catalog adds those fields — do not alias PackSize.
    /// </summary>
    private static AssistantProductPackaging ToPackaging(
        Guid productId,
        string name,
        int piecesPerCarton,
        int packSize,
        int minOrderQuantity,
        int maxOrderQuantity,
        int piecesPerBox = 0,
        int piecesPerPackage = 0) =>
        new(
            productId,
            name,
            piecesPerCarton <= 0 ? 1 : piecesPerCarton,
            packSize <= 0 ? 1 : packSize,
            minOrderQuantity <= 0 ? 1 : minOrderQuantity,
            maxOrderQuantity <= 0 ? int.MaxValue : maxOrderQuantity,
            piecesPerBox < 0 ? 0 : piecesPerBox,
            piecesPerPackage < 0 ? 0 : piecesPerPackage);
}
