using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Domain;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal static class DiscountSuggestionQuoteBatching
{
    public sealed record QuoteBatch(
        int Index,
        DiscountQuoteAlternative Baseline,
        DiscountQuoteAlternative[] Proposals)
    {
        public DiscountQuoteAlternative[] Alternatives => [Baseline, .. Proposals];
        public int Size => Proposals.Length + 1;
    }

    public sealed record QuoteBatchPlan(
        DiscountQuoteAlternative Baseline,
        DiscountQuoteAlternative[] DistinctProposals,
        IReadOnlyList<QuoteBatch> Batches,
        int RawAlternativeCount,
        int DistinctAlternativeCount,
        int DuplicateAlternativeCount);

    public sealed record QuoteBatchExecution(
        CheckoutDiscountQuote? BaselineQuote,
        IReadOnlyDictionary<Guid, CheckoutDiscountQuote> QuotesByKey,
        int SuccessfulBatchCount,
        int FailedBatchCount,
        int AlternativeBatchCount,
        int AlternativeBatchSize,
        bool BaselineInvalid,
        bool PartialFailure,
        string? FailureReason);

    public static QuoteBatchPlan Plan(
        DiscountQuoteAlternative baseline,
        IReadOnlyList<DiscountQuoteAlternative> proposals,
        int rawAlternativeCount)
    {
        DiscountQuoteAlternative[] distinctProposals = [.. proposals];
        var batches = new List<QuoteBatch>();
        int index = 0;
        foreach (DiscountQuoteAlternative[] chunk in distinctProposals.Chunk(
                     DiscountQuoteLimits.MaxProposalsPerBatchWithBaseline))
        {
            batches.Add(new QuoteBatch(index++, baseline, chunk));
        }

        return new QuoteBatchPlan(
            baseline,
            distinctProposals,
            batches,
            rawAlternativeCount,
            distinctProposals.Length + 1,
            Math.Max(0, rawAlternativeCount - (distinctProposals.Length + 1)));
    }

    public static async Task<QuoteBatchExecution> ExecuteAsync(
        QuoteBatchPlan plan,
        Func<IReadOnlyList<DiscountQuoteAlternative>, CancellationToken, Task<Result<IReadOnlyList<DiscountQuoteAlternativeResult>>>> sendBatch,
        CancellationToken cancellationToken)
    {
        if (plan.Batches.Count == 0)
        {
            return new QuoteBatchExecution(
                null,
                new Dictionary<Guid, CheckoutDiscountQuote>(),
                0,
                0,
                0,
                0,
                BaselineInvalid: true,
                PartialFailure: false,
                "EmptyAlternatives");
        }

        var quotes = new Dictionary<Guid, CheckoutDiscountQuote>();
        CheckoutDiscountQuote? baselineQuote = null;
        int successful = 0;
        int failed = 0;
        int maxBatchSize = 0;
        string? failureReason = null;

        foreach (QuoteBatch batch in plan.Batches)
        {
            cancellationToken.ThrowIfCancellationRequested();
            maxBatchSize = Math.Max(maxBatchSize, batch.Size);
            if (batch.Size > DiscountQuoteLimits.MaxAlternatives)
            {
                failed++;
                failureReason = "TooManyAlternatives";
                continue;
            }

            Result<IReadOnlyList<DiscountQuoteAlternativeResult>> sent =
                await sendBatch(batch.Alternatives, cancellationToken);
            if (sent.IsFailure)
            {
                failed++;
                failureReason = sent.Error.Code;
                continue;
            }

            Dictionary<Guid, CheckoutDiscountQuote> batchQuotes = [];
            bool incomplete = false;
            foreach (DiscountQuoteAlternativeResult item in sent.Value)
            {
                if (item.Key == Guid.Empty || !batchQuotes.TryAdd(item.Key, item.Quote))
                {
                    incomplete = true;
                    break;
                }
            }

            if (incomplete
                || !batchQuotes.TryGetValue(plan.Baseline.Key, out CheckoutDiscountQuote? batchBaseline)
                || batch.Proposals.Any(proposal => !batchQuotes.ContainsKey(proposal.Key)))
            {
                failed++;
                failureReason = "Ordering.DiscountQuoteIncomplete";
                continue;
            }

            if (baselineQuote is null)
            {
                baselineQuote = batchBaseline;
            }
            else if (!QuotesEqual(baselineQuote, batchBaseline))
            {
                return new QuoteBatchExecution(
                    baselineQuote,
                    quotes,
                    successful,
                    failed + 1,
                    plan.Batches.Count,
                    maxBatchSize,
                    BaselineInvalid: true,
                    PartialFailure: successful > 0,
                    "BaselineMismatch");
            }

            foreach (DiscountQuoteAlternative proposal in batch.Proposals)
            {
                quotes[proposal.Key] = batchQuotes[proposal.Key];
            }

            successful++;
        }

        if (baselineQuote is not null)
        {
            quotes[plan.Baseline.Key] = baselineQuote;
        }

        bool baselineInvalid = baselineQuote is null;
        return new QuoteBatchExecution(
            baselineQuote,
            quotes,
            successful,
            failed,
            plan.Batches.Count,
            maxBatchSize,
            baselineInvalid,
            PartialFailure: failed > 0 && successful > 0,
            failureReason);
    }

    internal static bool QuotesEqual(CheckoutDiscountQuote left, CheckoutDiscountQuote right) =>
        left.SubtotalMinorUnits == right.SubtotalMinorUnits
        && left.DiscountMinorUnits == right.DiscountMinorUnits
        && left.TotalMinorUnits == right.TotalMinorUnits
        && left.Applied.Count == right.Applied.Count
        && left.Applied.Zip(right.Applied).All(pair =>
            pair.First.DiscountId == pair.Second.DiscountId
            && pair.First.AmountMinorUnits == pair.Second.AmountMinorUnits
            && pair.First.AppliedTierPercent == pair.Second.AppliedTierPercent
            && pair.First.AppliedTierFixedAmountMinorUnits == pair.Second.AppliedTierFixedAmountMinorUnits);
}
