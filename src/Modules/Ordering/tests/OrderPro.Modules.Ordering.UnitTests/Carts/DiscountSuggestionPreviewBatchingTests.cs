using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;
using OrderPro.Modules.Ordering.Domain;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class DiscountSuggestionPreviewBatchingTests
{
    [Fact]
    public async Task Empty_input_does_not_call_engagement()
    {
        int calls = 0;
        Result<IReadOnlyList<CartPricePreviewResult>> result =
            await DiscountSuggestionPreviewBatching.ExecuteAsync(
                [],
                (_, _) =>
                {
                    calls++;
                    return Task.FromResult(Result.Success<IReadOnlyList<CartPricePreviewResult>>([]));
                },
                cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task One_hundred_unique_inputs_send_one_batch_of_100()
    {
        List<int> batchSizes = [];
        CartPricePreviewLine[] lines =
        [
            .. Enumerable.Range(0, 100).Select(index => Line(index, quantity: index + 1))
        ];

        Result<IReadOnlyList<CartPricePreviewResult>> result =
            await DiscountSuggestionPreviewBatching.ExecuteAsync(
                lines,
                (batch, _) =>
                {
                    batchSizes.Add(batch.Count);
                    return Task.FromResult(Echo(batch));
                },
                cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal([100], batchSizes);
        Assert.Equal(100, result.Value.Count);
        Assert.All(
            result.Value.Zip(lines),
            pair =>
            {
                Assert.Equal(pair.Second.ItemId, pair.First.ItemId);
                Assert.Equal(pair.Second.Quantity, pair.First.Quantity);
                Assert.Equal(pair.Second.Quantity, pair.First.DiscountPercent);
            });
    }

    [Fact]
    public async Task One_hundred_one_unique_inputs_send_batches_of_100_and_1_without_dropping()
    {
        List<int> batchSizes = [];
        CartPricePreviewLine[] lines =
        [
            .. Enumerable.Range(0, 101).Select(index => Line(index, quantity: index + 1))
        ];

        Result<IReadOnlyList<CartPricePreviewResult>> result =
            await DiscountSuggestionPreviewBatching.ExecuteAsync(
                lines,
                (batch, _) =>
                {
                    Assert.True(batch.Count <= 100);
                    batchSizes.Add(batch.Count);
                    return Task.FromResult(Echo(batch));
                },
                cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal([100, 1], batchSizes);
        Assert.Equal(101, result.Value.Count);
        Assert.Equal(lines[^1].ItemId, result.Value[^1].ItemId);
        Assert.Equal(101, result.Value[^1].Quantity);
    }

    [Fact]
    public async Task Identical_computational_inputs_dedupe_to_one_call_and_expand_to_all_options()
    {
        List<int> batchSizes = [];
        var itemA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var itemB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var productId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        CartPricePreviewLine shared = new(productId, 1_000, 12, 6, [], null, itemA);
        CartPricePreviewLine[] lines =
        [
            shared,
            shared with { ItemId = itemB }
        ];

        Result<IReadOnlyList<CartPricePreviewResult>> result =
            await DiscountSuggestionPreviewBatching.ExecuteAsync(
                lines,
                (batch, _) =>
                {
                    batchSizes.Add(batch.Count);
                    return Task.FromResult(Echo(batch, percent: 25m));
                },
                cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal([1], batchSizes);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal(itemA, result.Value[0].ItemId);
        Assert.Equal(itemB, result.Value[1].ItemId);
        Assert.All(result.Value, preview => Assert.Equal(25m, preview.DiscountPercent));
        Assert.All(result.Value, preview => Assert.Equal(12, preview.Quantity));
    }

    [Fact]
    public async Task Same_item_with_quantities_12_and_24_keeps_distinct_previews_even_across_batches()
    {
        var itemId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        CartPricePreviewLine[] lines =
        [
            .. Enumerable.Range(0, 99).Select(index => Line(index, quantity: index + 1)),
            new(Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee"), 2_000, 12, 1, [], null, itemId),
            new(Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee"), 2_000, 24, 1, [], null, itemId)
        ];

        Result<IReadOnlyList<CartPricePreviewResult>> result =
            await DiscountSuggestionPreviewBatching.ExecuteAsync(
                lines,
                (batch, _) =>
                {
                    Assert.True(batch.Count <= 100);
                    return Task.FromResult(Echo(batch));
                },
                cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(101, result.Value.Count);
        CartPricePreviewResult twelve = Assert.Single(result.Value, preview =>
            preview.ItemId == itemId && preview.Quantity == 12);
        CartPricePreviewResult twentyFour = Assert.Single(result.Value, preview =>
            preview.ItemId == itemId && preview.Quantity == 24);
        Assert.Equal(12m, twelve.DiscountPercent);
        Assert.Equal(24m, twentyFour.DiscountPercent);
    }

    [Fact]
    public async Task Missing_duplicate_or_unknown_correlation_fails_without_silent_remap()
    {
        CartPricePreviewLine[] lines = [Line(1, 12), Line(2, 24)];

        Result<IReadOnlyList<CartPricePreviewResult>> missing =
            await DiscountSuggestionPreviewBatching.ExecuteAsync(
                lines,
                (batch, _) =>
                {
                    CartPricePreviewResult only = Echo(batch).Value[0];
                    return Task.FromResult(Result.Success<IReadOnlyList<CartPricePreviewResult>>([only]));
                },
                cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(missing.IsFailure);
        Assert.Equal(OrderingErrors.DiscountQuoteFailed, missing.Error);

        Result<IReadOnlyList<CartPricePreviewResult>> unknown =
            await DiscountSuggestionPreviewBatching.ExecuteAsync(
                lines,
                (batch, _) =>
                {
                    CartPricePreviewResult[] echoed = Echo(batch).Value.ToArray();
                    echoed[0] = echoed[0] with { CorrelationId = Guid.NewGuid() };
                    return Task.FromResult(Result.Success<IReadOnlyList<CartPricePreviewResult>>(echoed));
                },
                cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(unknown.IsFailure);
        Assert.Equal(OrderingErrors.DiscountQuoteFailed, unknown.Error);

        Result<IReadOnlyList<CartPricePreviewResult>> duplicate =
            await DiscountSuggestionPreviewBatching.ExecuteAsync(
                [Line(1, 12)],
                (batch, _) =>
                {
                    CartPricePreviewResult row = Echo(batch).Value[0];
                    return Task.FromResult(Result.Success<IReadOnlyList<CartPricePreviewResult>>([row, row]));
                },
                cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(duplicate.IsFailure);
        Assert.Equal(OrderingErrors.DiscountQuoteFailed, duplicate.Error);
    }

    [Fact]
    public async Task Second_batch_failure_surfaces_dependency_error_not_empty_success()
    {
        List<int> batchSizes = [];
        CartPricePreviewLine[] lines =
        [
            .. Enumerable.Range(0, 101).Select(index => Line(index, quantity: index + 1))
        ];

        Result<IReadOnlyList<CartPricePreviewResult>> result =
            await DiscountSuggestionPreviewBatching.ExecuteAsync(
                lines,
                (batch, _) =>
                {
                    batchSizes.Add(batch.Count);
                    if (batchSizes.Count == 1)
                    {
                        return Task.FromResult(Echo(batch));
                    }

                    return Task.FromResult(Result.Failure<IReadOnlyList<CartPricePreviewResult>>(
                        OrderingErrors.DiscountQuoteFailed));
                },
                cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal([100, 1], batchSizes);
        Assert.True(result.IsFailure);
        Assert.Equal(OrderingErrors.DiscountQuoteFailed, result.Error);
    }

    [Fact]
    public void Plan_reports_batch_counts_for_acceptance_thresholds()
    {
        Assert.Equal(0, DiscountSuggestionPreviewBatching.Plan([]).BatchCount);
        Assert.Equal(1, DiscountSuggestionPreviewBatching.Plan(
            [.. Enumerable.Range(0, 100).Select(index => Line(index, index + 1))]).BatchCount);
        Assert.Equal(2, DiscountSuggestionPreviewBatching.Plan(
            [.. Enumerable.Range(0, 101).Select(index => Line(index, index + 1))]).BatchCount);
        Assert.Equal(3, DiscountSuggestionPreviewBatching.Plan(
            [.. Enumerable.Range(0, 250).Select(index => Line(index, index + 1))]).BatchCount);
        Assert.Equal(6, DiscountSuggestionPreviewBatching.Plan(
            [.. Enumerable.Range(0, 517).Select(index => Line(index, index + 1))]).BatchCount);
        Assert.Equal(1, DiscountSuggestionPreviewBatching.Plan(
        [
            Line(1, 12),
            Line(1, 12) with { ItemId = Guid.NewGuid() }
        ]).UniqueCount);
    }

    private static CartPricePreviewLine Line(int seed, int quantity) =>
        new(
            Guid.Parse($"10000000-0000-0000-0000-{seed + 1:D12}"),
            1_000 + seed,
            quantity,
            1,
            [],
            null,
            Guid.Parse($"20000000-0000-0000-0000-{seed + 1:D12}"));

    private static Result<IReadOnlyList<CartPricePreviewResult>> Echo(
        IReadOnlyList<CartPricePreviewLine> batch,
        decimal? percent = null) =>
        Result.Success<IReadOnlyList<CartPricePreviewResult>>(
        [
            .. batch.Select(line => new CartPricePreviewResult(
                line.ProductId,
                percent ?? line.Quantity,
                SuggestedQuantity: line.Quantity,
                ItemId: line.ItemId,
                Quantity: line.Quantity,
                CorrelationId: line.CorrelationId))
        ]);
}
