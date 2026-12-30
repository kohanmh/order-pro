using System.Diagnostics;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Domain;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

/// <summary>
/// Loads Catalog discount facts in sequential batches that respect the Catalog
/// 100-id contract. Incomplete, contradictory, or unrequested rows fail closed.
/// </summary>
internal static class DiscountSuggestionCatalogFactsBatching
{
    public const int MaxProductIdsPerCall = CatalogProductDiscountFactsLimits.MaxProductIds;

    public sealed record BatchLog(
        int BatchNumber,
        int BatchSize,
        long DurationMs,
        int ReturnedCount,
        string Result,
        string? ErrorCode);

    public sealed record LoadOutcome(
        IReadOnlyDictionary<Guid, CatalogDiscountFacts> Facts,
        int InputCount,
        int DistinctCount,
        int BatchCount,
        int MaxBatchSize,
        int ReturnedCount,
        int MissingCount);

    public static Guid[] Normalize(IReadOnlyList<Guid> productIds) =>
    [
        .. productIds.Where(id => id != Guid.Empty).Distinct()
    ];

    public static async Task<Result<LoadOutcome>> LoadAsync(
        ICatalogPromotionApi catalog,
        IReadOnlyList<Guid> productIds,
        Guid customerId,
        Guid storeId,
        Guid actorUserId,
        Func<CatalogProductDiscountFacts, CatalogDiscountFacts> map,
        Action<BatchLog>? onBatch = null,
        CancellationToken cancellationToken = default)
    {
        int inputCount = productIds.Count;
        Guid[] distinctProductIds = Normalize(productIds);
        if (distinctProductIds.Length == 0)
        {
            return new LoadOutcome(
                new Dictionary<Guid, CatalogDiscountFacts>(),
                inputCount,
                0,
                0,
                0,
                0,
                0);
        }

        HashSet<Guid> requested = distinctProductIds.ToHashSet();
        Dictionary<Guid, CatalogDiscountFacts> merged = new(distinctProductIds.Length);
        int batchCount = 0;
        int maxBatchSize = 0;
        int returnedCount = 0;

        foreach (Guid[] batch in distinctProductIds.Chunk(MaxProductIdsPerCall))
        {
            cancellationToken.ThrowIfCancellationRequested();
            batchCount++;
            maxBatchSize = Math.Max(maxBatchSize, batch.Length);
            var timer = Stopwatch.StartNew();
            Result<IReadOnlyList<CatalogProductDiscountFacts>> result =
                await catalog.GetProductDiscountFactsManyAsync(
                    batch,
                    customerId,
                    storeId,
                    actorUserId,
                    cancellationToken);
            if (result.IsFailure)
            {
                onBatch?.Invoke(new BatchLog(
                    batchCount,
                    batch.Length,
                    timer.ElapsedMilliseconds,
                    0,
                    "failure",
                    result.Error.Code));
                return Result.Failure<LoadOutcome>(result.Error);
            }

            Result merge = MergeBatch(batch, requested, result.Value, map, merged);
            returnedCount += result.Value.Count;
            if (merge.IsFailure)
            {
                onBatch?.Invoke(new BatchLog(
                    batchCount,
                    batch.Length,
                    timer.ElapsedMilliseconds,
                    result.Value.Count,
                    "invalid",
                    merge.Error.Code));
                return Result.Failure<LoadOutcome>(merge.Error);
            }

            onBatch?.Invoke(new BatchLog(
                batchCount,
                batch.Length,
                timer.ElapsedMilliseconds,
                result.Value.Count,
                "success",
                null));
        }

        int missingCount = distinctProductIds.Count(id => !merged.ContainsKey(id));
        if (missingCount > 0 || merged.Count != distinctProductIds.Length)
        {
            return Result.Failure<LoadOutcome>(OrderingErrors.CatalogFactsFailed);
        }

        return new LoadOutcome(
            merged,
            inputCount,
            distinctProductIds.Length,
            batchCount,
            maxBatchSize,
            returnedCount,
            missingCount);
    }

    private static Result MergeBatch(
        Guid[] batch,
        HashSet<Guid> requested,
        IReadOnlyList<CatalogProductDiscountFacts> rows,
        Func<CatalogProductDiscountFacts, CatalogDiscountFacts> map,
        Dictionary<Guid, CatalogDiscountFacts> merged)
    {
        HashSet<Guid> batchIds = batch.ToHashSet();
        Dictionary<Guid, CatalogDiscountFacts> seenInBatch = new(batch.Length);
        foreach (CatalogProductDiscountFacts row in rows)
        {
            if (row.ProductId == Guid.Empty || !requested.Contains(row.ProductId) || !batchIds.Contains(row.ProductId))
            {
                return Result.Failure(OrderingErrors.CatalogFactsFailed);
            }

            CatalogDiscountFacts mapped = map(row);
            if (seenInBatch.TryGetValue(row.ProductId, out CatalogDiscountFacts? existingInBatch))
            {
                if (!FactsEqual(existingInBatch, mapped))
                {
                    return Result.Failure(OrderingErrors.CatalogFactsFailed);
                }

                continue;
            }

            if (merged.TryGetValue(row.ProductId, out CatalogDiscountFacts? existingMerged)
                && !FactsEqual(existingMerged, mapped))
            {
                return Result.Failure(OrderingErrors.CatalogFactsFailed);
            }

            seenInBatch[row.ProductId] = mapped;
            merged[row.ProductId] = mapped;
        }

        if (batch.Any(id => !seenInBatch.ContainsKey(id)))
        {
            return Result.Failure(OrderingErrors.CatalogFactsFailed);
        }

        return Result.Success();
    }

    private static bool FactsEqual(CatalogDiscountFacts left, CatalogDiscountFacts right) =>
        left.ProductId == right.ProductId
        && left.ProductName == right.ProductName
        && left.ProductSku == right.ProductSku
        && left.Unit == right.Unit
        && left.MinOrderQuantity == right.MinOrderQuantity
        && left.MaxOrderQuantity == right.MaxOrderQuantity
        && left.PackSize == right.PackSize
        && left.PiecesPerCarton == right.PiecesPerCarton
        && left.TaxPercent == right.TaxPercent
        && SequenceEqual(left.CategoryIds, right.CategoryIds)
        && SequenceEqual(left.AllowedPaymentMethodIds, right.AllowedPaymentMethodIds)
        && SequenceEqual(left.AllowedDeliveryMethodIds, right.AllowedDeliveryMethodIds);

    private static bool SequenceEqual(IReadOnlyList<Guid>? left, IReadOnlyList<Guid>? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null)
        {
            return left is null && right is null;
        }

        return left.SequenceEqual(right);
    }
}
