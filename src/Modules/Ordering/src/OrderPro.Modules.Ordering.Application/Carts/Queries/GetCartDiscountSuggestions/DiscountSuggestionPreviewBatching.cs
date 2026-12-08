using System.Diagnostics;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Domain;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal static class DiscountSuggestionPreviewBatching
{
    public const int MaxLinesPerCall = 100;

    public readonly record struct PreviewInputKey(
        Guid ProductId,
        int Quantity,
        long UnitPriceMinorUnits,
        int PiecesPerCarton,
        Guid VendorId,
        string CategoryFingerprint)
    {
        public static PreviewInputKey From(CartPricePreviewLine line) =>
            new(
                line.ProductId,
                line.Quantity,
                line.UnitPriceMinorUnits,
                line.PiecesPerCarton,
                line.VendorId ?? Guid.Empty,
                CategoryFingerprintOf(line.CategoryIds));
    }

    public sealed record UniquePreviewRequest(
        PreviewInputKey Key,
        Guid CorrelationId,
        CartPricePreviewLine Line,
        IReadOnlyList<int> SourceIndexes);

    public sealed record PreviewBatchPlan(
        IReadOnlyList<UniquePreviewRequest> UniqueRequests,
        int SourceCount,
        int UniqueCount,
        int BatchCount);

    public sealed record PreviewStageLog(
        int SourceOptionCount,
        int UniqueLineCount,
        int BatchCount,
        int? FailedBatchSize,
        long ElapsedMilliseconds,
        string? ErrorCode);

    public static string CategoryFingerprintOf(IReadOnlyList<Guid>? categoryIds)
    {
        if (categoryIds is null || categoryIds.Count == 0)
        {
            return string.Empty;
        }

        Guid[] ordered = [.. categoryIds.Distinct().OrderBy(id => id)];
        return string.Join(',', ordered);
    }

    public static PreviewBatchPlan Plan(IReadOnlyList<CartPricePreviewLine> lines)
    {
        if (lines.Count == 0)
        {
            return new PreviewBatchPlan([], 0, 0, 0);
        }

        Dictionary<PreviewInputKey, List<int>> groups = [];
        for (int index = 0; index < lines.Count; index++)
        {
            var key = PreviewInputKey.From(lines[index]);
            if (!groups.TryGetValue(key, out List<int>? indexes))
            {
                indexes = [];
                groups[key] = indexes;
            }

            indexes.Add(index);
        }

        UniquePreviewRequest[] unique =
        [
            .. groups.Select(pair =>
            {
                CartPricePreviewLine prototype = lines[pair.Value[0]];
                var correlationId = Guid.NewGuid();
                return new UniquePreviewRequest(
                    pair.Key,
                    correlationId,
                    prototype with { CorrelationId = correlationId },
                    pair.Value);
            })
        ];

        int batchCount = unique.Length == 0
            ? 0
            : (unique.Length + MaxLinesPerCall - 1) / MaxLinesPerCall;
        return new PreviewBatchPlan(unique, lines.Count, unique.Length, batchCount);
    }

    public static IEnumerable<UniquePreviewRequest[]> Chunk(IReadOnlyList<UniquePreviewRequest> unique) =>
        unique.Chunk(MaxLinesPerCall);

    public static Result<IReadOnlyList<CartPricePreviewResult>> Align(
        IReadOnlyList<CartPricePreviewLine> sourceLines,
        PreviewBatchPlan plan,
        IReadOnlyDictionary<Guid, CartPricePreviewResult> byCorrelationId)
    {
        if (plan.UniqueCount != byCorrelationId.Count
            || byCorrelationId.Values.Select(item => item.CorrelationId).Distinct().Count() != byCorrelationId.Count)
        {
            return Result.Failure<IReadOnlyList<CartPricePreviewResult>>(OrderingErrors.DiscountQuoteFailed);
        }

        var aligned = new CartPricePreviewResult?[sourceLines.Count];
        foreach (UniquePreviewRequest unique in plan.UniqueRequests)
        {
            if (!byCorrelationId.TryGetValue(unique.CorrelationId, out CartPricePreviewResult? preview))
            {
                return Result.Failure<IReadOnlyList<CartPricePreviewResult>>(OrderingErrors.DiscountQuoteFailed);
            }

            foreach (int sourceIndex in unique.SourceIndexes)
            {
                CartPricePreviewLine source = sourceLines[sourceIndex];
                aligned[sourceIndex] = preview with
                {
                    ItemId = source.ItemId,
                    Quantity = source.Quantity,
                    CorrelationId = unique.CorrelationId
                };
            }
        }

        if (aligned.Any(item => item is null))
        {
            return Result.Failure<IReadOnlyList<CartPricePreviewResult>>(OrderingErrors.DiscountQuoteFailed);
        }

        return Result.Success<IReadOnlyList<CartPricePreviewResult>>(aligned!);
    }

    public static Result<IReadOnlyDictionary<Guid, CartPricePreviewResult>> IndexByCorrelation(
        IReadOnlyList<CartPricePreviewResult> previews,
        IReadOnlySet<Guid> expectedCorrelationIds)
    {
        if (previews.Count != expectedCorrelationIds.Count)
        {
            return Result.Failure<IReadOnlyDictionary<Guid, CartPricePreviewResult>>(
                OrderingErrors.DiscountQuoteFailed);
        }

        Dictionary<Guid, CartPricePreviewResult> indexed = new(previews.Count);
        foreach (CartPricePreviewResult preview in previews)
        {
            if (preview.CorrelationId == Guid.Empty
                || !expectedCorrelationIds.Contains(preview.CorrelationId)
                || !indexed.TryAdd(preview.CorrelationId, preview))
            {
                return Result.Failure<IReadOnlyDictionary<Guid, CartPricePreviewResult>>(
                    OrderingErrors.DiscountQuoteFailed);
            }
        }

        return indexed;
    }

    public static async Task<Result<IReadOnlyList<CartPricePreviewResult>>> ExecuteAsync(
        IReadOnlyList<CartPricePreviewLine> lines,
        Func<IReadOnlyList<CartPricePreviewLine>, CancellationToken, Task<Result<IReadOnlyList<CartPricePreviewResult>>>> sendBatch,
        Action<PreviewStageLog>? onStageComplete = null,
        CancellationToken cancellationToken = default)
    {
        if (lines.Count == 0)
        {
            onStageComplete?.Invoke(new PreviewStageLog(0, 0, 0, null, 0, null));
            return Result.Success<IReadOnlyList<CartPricePreviewResult>>([]);
        }

        PreviewBatchPlan plan = Plan(lines);
        var byCorrelation = new Dictionary<Guid, CartPricePreviewResult>(plan.UniqueCount);
        var timer = Stopwatch.StartNew();

        foreach (UniquePreviewRequest[] batch in Chunk(plan.UniqueRequests))
        {
            Result<IReadOnlyList<CartPricePreviewResult>> sent = await sendBatch(
                [.. batch.Select(item => item.Line)],
                cancellationToken);
            if (sent.IsFailure)
            {
                onStageComplete?.Invoke(new PreviewStageLog(
                    plan.SourceCount,
                    plan.UniqueCount,
                    plan.BatchCount,
                    batch.Length,
                    timer.ElapsedMilliseconds,
                    sent.Error.Code));
                return Result.Failure<IReadOnlyList<CartPricePreviewResult>>(sent.Error);
            }

            Result<IReadOnlyDictionary<Guid, CartPricePreviewResult>> indexed = IndexByCorrelation(
                sent.Value,
                batch.Select(item => item.CorrelationId).ToHashSet());
            if (indexed.IsFailure)
            {
                onStageComplete?.Invoke(new PreviewStageLog(
                    plan.SourceCount,
                    plan.UniqueCount,
                    plan.BatchCount,
                    batch.Length,
                    timer.ElapsedMilliseconds,
                    "Ordering.DiscountPreviewIncomplete"));
                return Result.Failure<IReadOnlyList<CartPricePreviewResult>>(indexed.Error);
            }

            foreach ((Guid correlationId, CartPricePreviewResult preview) in indexed.Value)
            {
                byCorrelation.Add(correlationId, preview);
            }
        }

        Result<IReadOnlyList<CartPricePreviewResult>> aligned = Align(lines, plan, byCorrelation);
        onStageComplete?.Invoke(new PreviewStageLog(
            plan.SourceCount,
            plan.UniqueCount,
            plan.BatchCount,
            aligned.IsFailure ? plan.UniqueCount : null,
            timer.ElapsedMilliseconds,
            aligned.IsFailure ? "Ordering.DiscountPreviewIncomplete" : null));
        return aligned;
    }
}
