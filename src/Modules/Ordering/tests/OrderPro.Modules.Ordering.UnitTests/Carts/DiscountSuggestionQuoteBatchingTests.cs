using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;
using OrderPro.Modules.Ordering.Domain;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class DiscountSuggestionQuoteBatchingTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(98, 1)]
    [InlineData(99, 1)]
    [InlineData(100, 2)]
    [InlineData(101, 2)]
    [InlineData(154, 2)]
    [InlineData(198, 2)]
    [InlineData(199, 3)]
    [InlineData(202, 3)]
    [InlineData(250, 3)]
    [InlineData(500, 6)]
    [InlineData(1000, 11)]
    public void Batch_count_matches_shared_baseline_contract(int proposalCount, int expectedBatches)
    {
        DiscountQuoteAlternative baseline = Alternative();
        DiscountQuoteAlternative[] proposals =
        [
            .. Enumerable.Range(0, proposalCount).Select(_ => Alternative())
        ];

        DiscountSuggestionQuoteBatching.QuoteBatchPlan plan =
            DiscountSuggestionQuoteBatching.Plan(baseline, proposals, proposalCount + 1);

        Assert.Equal(expectedBatches, plan.Batches.Count);
        Assert.All(plan.Batches, batch =>
        {
            Assert.True(batch.Size <= 100);
            Assert.Equal(baseline.Key, batch.Baseline.Key);
            Assert.True(batch.Proposals.Length <= 99);
        });
        Assert.Equal(proposalCount, plan.Batches.Sum(batch => batch.Proposals.Length));
        Assert.Equal(
            proposals.Select(item => item.Key).OrderBy(key => key),
            plan.Batches.SelectMany(batch => batch.Proposals).Select(item => item.Key).OrderBy(key => key));
    }

    [Fact]
    public async Task Successful_batches_keep_every_proposal_key_and_hide_baseline_from_callers()
    {
        DiscountQuoteAlternative baseline = Alternative();
        DiscountQuoteAlternative[] proposals =
        [
            .. Enumerable.Range(0, 154).Select(_ => Alternative())
        ];
        DiscountSuggestionQuoteBatching.QuoteBatchPlan plan =
            DiscountSuggestionQuoteBatching.Plan(baseline, proposals, 155);
        List<int> sizes = [];

        DiscountSuggestionQuoteBatching.QuoteBatchExecution execution =
            await DiscountSuggestionQuoteBatching.ExecuteAsync(
                plan,
                (batch, _) =>
                {
                    sizes.Add(batch.Count);
                    return Task.FromResult(Echo(batch));
                },
                TestContext.Current.CancellationToken);

        Assert.False(execution.BaselineInvalid);
        Assert.Equal(2, execution.SuccessfulBatchCount);
        Assert.Equal(0, execution.FailedBatchCount);
        Assert.Equal([100, 56], sizes);
        Assert.Equal(154, proposals.Count(item => execution.QuotesByKey.ContainsKey(item.Key)));
        Assert.NotNull(execution.BaselineQuote);
    }

    [Fact]
    public async Task Failed_middle_batch_keeps_independently_quoted_proposals()
    {
        DiscountQuoteAlternative baseline = Alternative();
        DiscountQuoteAlternative[] proposals =
        [
            .. Enumerable.Range(0, 250).Select(_ => Alternative())
        ];
        DiscountSuggestionQuoteBatching.QuoteBatchPlan plan =
            DiscountSuggestionQuoteBatching.Plan(baseline, proposals, 251);
        int calls = 0;

        DiscountSuggestionQuoteBatching.QuoteBatchExecution execution =
            await DiscountSuggestionQuoteBatching.ExecuteAsync(
                plan,
                (batch, _) =>
                {
                    calls++;
                    if (calls == 2)
                    {
                        return Task.FromResult(Result.Failure<IReadOnlyList<DiscountQuoteAlternativeResult>>(
                            OrderingErrors.DiscountQuoteFailed));
                    }

                    return Task.FromResult(Echo(batch));
                },
                TestContext.Current.CancellationToken);

        Assert.True(execution.PartialFailure);
        Assert.Equal(2, execution.SuccessfulBatchCount);
        Assert.Equal(1, execution.FailedBatchCount);
        Assert.Equal(99 + 52, proposals.Count(item => execution.QuotesByKey.ContainsKey(item.Key)));
        Assert.DoesNotContain(plan.Batches[1].Proposals[0].Key, execution.QuotesByKey.Keys);
    }

    [Fact]
    public async Task Failed_last_batch_keeps_earlier_proposal_keys()
    {
        DiscountQuoteAlternative baseline = Alternative();
        DiscountQuoteAlternative[] proposals =
        [
            .. Enumerable.Range(0, 250).Select(_ => Alternative())
        ];
        DiscountSuggestionQuoteBatching.QuoteBatchPlan plan =
            DiscountSuggestionQuoteBatching.Plan(baseline, proposals, 251);
        int calls = 0;

        DiscountSuggestionQuoteBatching.QuoteBatchExecution execution =
            await DiscountSuggestionQuoteBatching.ExecuteAsync(
                plan,
                (batch, _) =>
                {
                    calls++;
                    if (calls == 3)
                    {
                        return Task.FromResult(Result.Failure<IReadOnlyList<DiscountQuoteAlternativeResult>>(
                            OrderingErrors.DiscountQuoteFailed));
                    }

                    return Task.FromResult(Echo(batch));
                },
                TestContext.Current.CancellationToken);

        Assert.True(execution.PartialFailure);
        Assert.Equal(2, execution.SuccessfulBatchCount);
        Assert.Equal(1, execution.FailedBatchCount);
        Assert.Equal(99 + 99, proposals.Count(item => execution.QuotesByKey.ContainsKey(item.Key)));
        Assert.DoesNotContain(plan.Batches[2].Proposals[0].Key, execution.QuotesByKey.Keys);
    }

    [Fact]
    public async Task Failed_all_batches_returns_no_proposal_quotes()
    {
        DiscountQuoteAlternative baseline = Alternative();
        DiscountQuoteAlternative[] proposals =
        [
            .. Enumerable.Range(0, 100).Select(_ => Alternative())
        ];
        DiscountSuggestionQuoteBatching.QuoteBatchPlan plan =
            DiscountSuggestionQuoteBatching.Plan(baseline, proposals, 101);

        DiscountSuggestionQuoteBatching.QuoteBatchExecution execution =
            await DiscountSuggestionQuoteBatching.ExecuteAsync(
                plan,
                (_, _) => Task.FromResult(Result.Failure<IReadOnlyList<DiscountQuoteAlternativeResult>>(
                    OrderingErrors.DiscountQuoteFailed)),
                TestContext.Current.CancellationToken);

        Assert.True(execution.BaselineInvalid);
        Assert.Equal(0, execution.SuccessfulBatchCount);
        Assert.Equal(2, execution.FailedBatchCount);
        Assert.False(execution.PartialFailure);
    }

    [Fact]
    public async Task Failed_first_batch_marks_baseline_invalid()
    {
        DiscountQuoteAlternative baseline = Alternative();
        DiscountQuoteAlternative[] proposals = [Alternative()];
        DiscountSuggestionQuoteBatching.QuoteBatchPlan plan =
            DiscountSuggestionQuoteBatching.Plan(baseline, proposals, 2);

        DiscountSuggestionQuoteBatching.QuoteBatchExecution execution =
            await DiscountSuggestionQuoteBatching.ExecuteAsync(
                plan,
                (_, _) => Task.FromResult(Result.Failure<IReadOnlyList<DiscountQuoteAlternativeResult>>(
                    OrderingErrors.DiscountQuoteFailed)),
                TestContext.Current.CancellationToken);

        Assert.True(execution.BaselineInvalid);
        Assert.Equal(0, execution.SuccessfulBatchCount);
        Assert.False(execution.PartialFailure);
    }

    [Fact]
    public async Task Baseline_mismatch_is_not_ignored()
    {
        DiscountQuoteAlternative baseline = Alternative();
        DiscountQuoteAlternative[] proposals =
        [
            .. Enumerable.Range(0, 100).Select(_ => Alternative())
        ];
        DiscountSuggestionQuoteBatching.QuoteBatchPlan plan =
            DiscountSuggestionQuoteBatching.Plan(baseline, proposals, 101);
        int calls = 0;

        DiscountSuggestionQuoteBatching.QuoteBatchExecution execution =
            await DiscountSuggestionQuoteBatching.ExecuteAsync(
                plan,
                (batch, _) =>
                {
                    calls++;
                    Result<IReadOnlyList<DiscountQuoteAlternativeResult>> echoed = Echo(batch);
                    if (calls == 2)
                    {
                        DiscountQuoteAlternativeResult[] mutated =
                        [
                            .. echoed.Value.Select(item => item.Key == baseline.Key
                                ? item with
                                {
                                    Quote = item.Quote with { TotalMinorUnits = item.Quote.TotalMinorUnits + 1 }
                                }
                                : item)
                        ];
                        return Task.FromResult(Result.Success<IReadOnlyList<DiscountQuoteAlternativeResult>>(mutated));
                    }

                    return Task.FromResult(echoed);
                },
                TestContext.Current.CancellationToken);

        Assert.True(execution.BaselineInvalid);
        Assert.Equal("BaselineMismatch", execution.FailureReason);
    }

    [Fact]
    public async Task Cancellation_stops_remaining_batches()
    {
        DiscountQuoteAlternative baseline = Alternative();
        DiscountQuoteAlternative[] proposals =
        [
            .. Enumerable.Range(0, 100).Select(_ => Alternative())
        ];
        DiscountSuggestionQuoteBatching.QuoteBatchPlan plan =
            DiscountSuggestionQuoteBatching.Plan(baseline, proposals, 101);
        using var cts = new CancellationTokenSource();
        int calls = 0;

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            DiscountSuggestionQuoteBatching.ExecuteAsync(
                plan,
                async (batch, token) =>
                {
                    calls++;
                    await cts.CancelAsync();
                    token.ThrowIfCancellationRequested();
                    return Echo(batch);
                },
                cts.Token));

        Assert.Equal(1, calls);
    }

    [Fact]
    public void Deduplicate_does_not_merge_different_financial_lines()
    {
        var firstKey = Guid.NewGuid();
        var secondKey = Guid.NewGuid();
        DiscountQuoteLine twelve = Line(quantity: 12);
        DiscountQuoteLine twentyFour = twelve with { Quantity = 24 };
        (DiscountQuoteAlternative[] distinct, IReadOnlyDictionary<Guid, Guid> keys) =
            DiscountSuggestionQuoteDeduplication.Deduplicate(
            [
                new DiscountQuoteAlternative(firstKey, [twelve]),
                new DiscountQuoteAlternative(secondKey, [twentyFour])
            ]);

        Assert.Equal(2, distinct.Length);
        Assert.Equal(firstKey, keys[firstKey]);
        Assert.Equal(secondKey, keys[secondKey]);
    }

    private static Result<IReadOnlyList<DiscountQuoteAlternativeResult>> Echo(
        IReadOnlyList<DiscountQuoteAlternative> batch) =>
        Result.Success<IReadOnlyList<DiscountQuoteAlternativeResult>>(
        [
            .. batch.Select(item => new DiscountQuoteAlternativeResult(
                item.Key,
                new CheckoutDiscountQuote(10_000, 0, 10_000, [])))
        ]);

    private static DiscountQuoteAlternative Alternative() =>
        new(Guid.NewGuid(), [Line(1)]);

    private static DiscountQuoteLine Line(int quantity) =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), quantity, 10_000, 12, []);
}
