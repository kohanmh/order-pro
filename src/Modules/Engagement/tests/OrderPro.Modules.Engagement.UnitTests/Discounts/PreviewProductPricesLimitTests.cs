using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.PreviewProductPrices;
using OrderPro.Modules.Engagement.Domain.Discounts;
using System.Data.Common;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class PreviewProductPricesLimitTests
{
    [Fact]
    public async Task Handler_rejects_more_than_100_preview_lines_as_invalid_preview()
    {
        var handler = new PreviewProductPricesQueryHandler(
            new ThrowingSchemeQueries(),
            new FixedClock(),
            null!, null!);
        PreviewProductPriceItem[] items =
        [
            .. Enumerable.Range(0, 101).Select(index => new PreviewProductPriceItem(
                Guid.Parse($"10000000-0000-0000-0000-{index + 1:D12}"),
                1_000,
                1,
                1,
                [],
                CorrelationId: Guid.NewGuid()))
        ];

        Result<IReadOnlyList<ProductPricePreviewItemResponse>> result = await handler.Handle(
            new PreviewProductPricesQuery(items, null, [], []),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(DiscountErrors.InvalidPreview, result.Error);
    }

    [Fact]
    public async Task Handler_allows_exactly_100_preview_lines_past_the_cap_check()
    {
        var handler = new PreviewProductPricesQueryHandler(
            new ThrowingSchemeQueries(),
            new FixedClock(),
            null!, null!);
        PreviewProductPriceItem[] items =
        [
            .. Enumerable.Range(0, 100).Select(index => new PreviewProductPriceItem(
                Guid.Parse($"10000000-0000-0000-0000-{index + 1:D12}"),
                1_000,
                1,
                1,
                []))
        ];

        InvalidOperationException thrown = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.Handle(
                new PreviewProductPricesQuery(items, null, [], []),
                TestContext.Current.CancellationToken));

        Assert.Contains("Database should not open for InvalidPreview rejection.", thrown.Message);
    }

    private sealed class FixedClock : IDateTimeProvider
    {
        public DateTime UtcNow => new(2026, 9, 29, 4, 0, 0, DateTimeKind.Utc);
        public DateTime Now => UtcNow;
    }

    private sealed class ThrowingSchemeQueries : IDiscountSchemeQueryRepository
    {
        public Task<IReadOnlyList<DiscountCandidate>> LoadRunningAsync(DateTime now, bool excludeRequiresCode, DiscountSchemeScope? scope = null, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Database should not open for InvalidPreview rejection.");
        public Task<IReadOnlyList<DiscountCandidate>> LoadByIdsAsync(IReadOnlyList<Guid> discountIds, Guid? customerId = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<DiscountCandidate?> LoadByIdAsync(Guid discountId, Guid? customerId = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<DiscountCandidate>> LoadAllAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<Guid, bool>> LoadCustomerAudienceAsync(Guid? customerId, IReadOnlyCollection<Guid> candidateDiscountIds, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}