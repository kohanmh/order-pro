using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Domain;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class AddProductsInProcessPricingTests
{
    [Fact]
    public async Task In_process_price_cart_maps_preview_and_quote_without_http()
    {
        var itemId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var engagement = new FakeEngagement(
            new EngagementCartPricingResult(
                true,
                [
                    new EngagementCartPricePreview(
                        productId,
                        8m,
                        0,
                        itemId,
                        1000,
                        9000,
                        8m)
                ],
                new EngagementCartQuote(
                    10000,
                    1000,
                    9000,
                    [
                        new EngagementAppliedCartDiscount(
                            Guid.NewGuid(),
                            "Test",
                            "",
                            1000,
                            0,
                            [new EngagementCartDiscountAllocation(itemId, 1000)])
                    ])));
        var client = new InProcessEngagementDiscountClient(engagement);

        Result<CartPricingBundle> priced = await client.PriceCartAsync(
            Guid.NewGuid(),
            [],
            [],
            [],
            [new CartPricePreviewLine(productId, 10000, 1, 1, [], null, itemId)],
            [new DiscountQuoteLine(itemId, productId, null, 1, 10000, 1, [])],
            "unused",
            CancellationToken.None);

        Assert.True(priced.IsSuccess);
        Assert.Single(priced.Value.Previews);
        Assert.Equal(itemId, priced.Value.Previews[0].ItemId);
        Assert.Equal(8m, priced.Value.Previews[0].MaxMarginPercent);
        Assert.NotNull(priced.Value.Quote);
        Assert.Equal(1000, priced.Value.Quote.DiscountMinorUnits);
        Assert.Equal(0, engagement.PreviewCalls);
        Assert.Equal(0, engagement.QuoteCalls);
        Assert.Equal(1, engagement.PriceCartCalls);
    }

    [Fact]
    public async Task In_process_price_cart_failure_keeps_fallback_path_available()
    {
        var engagement = new FakeEngagement(new EngagementCartPricingResult(false, [], null));
        var client = new InProcessEngagementDiscountClient(engagement);

        Result<CartPricingBundle> priced = await client.PriceCartAsync(
            Guid.NewGuid(),
            [],
            [],
            [],
            [new CartPricePreviewLine(Guid.NewGuid(), 1000, 1, 1, [], null)],
            [],
            "unused",
            CancellationToken.None);

        Assert.True(priced.IsFailure);
        Assert.Equal(OrderingErrors.DiscountQuoteFailed.Code, priced.Error.Code);
    }

    private sealed class FakeEngagement(EngagementCartPricingResult priceCart) : IEngagementPricingApi, IEngagementReservationApi
    {
        public int PriceCartCalls { get; private set; }
        public int PreviewCalls { get; private set; }
        public int QuoteCalls { get; private set; }

        public Task<IReadOnlyList<EngagementStaleReservation>> ListStaleReservationsAsync(
            DateTime olderThanUtc, int limit, DateTime? afterExpiresAtUtc = null,
            Guid? afterReservationId = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementReservationCommitResult> ReleaseReservationAsync(
            Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementReservationCommitResult> CommitReservationAsync(
            Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> IsReservationCommittedAsync(
            Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementReservationRecoveryStatus> GetReservationRecoveryStatusAsync(
            Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<EngagementPricePreviewResult>> PreviewProductPricesAsync(
            IReadOnlyList<EngagementPricePreviewItem> items, Guid? customerId,
            IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds,
            Guid? vendorId = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementCartPricingResult> PriceCartAsync(
            Guid? customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<string> couponCodes, IReadOnlyList<EngagementCartPriceLine> previewLines,
            IReadOnlyList<EngagementCartPriceLine> quoteLines, Guid? paymentMethodId = null,
            CancellationToken cancellationToken = default)
        {
            PriceCartCalls++;
            return Task.FromResult(priceCart);
        }

        public Task<EngagementCartPricingResult> PreviewCartPricesAsync(
            Guid? customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<EngagementCartPriceLine> lines, CancellationToken cancellationToken = default)
        {
            PreviewCalls++;
            return Task.FromResult(new EngagementCartPricingResult(false, [], null));
        }

        public Task<EngagementCartPricingResult> QuoteCartAsync(
            Guid customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<string> couponCodes, IReadOnlyList<EngagementCartPriceLine> lines,
            Guid? paymentMethodId = null, CancellationToken cancellationToken = default)
        {
            QuoteCalls++;
            return Task.FromResult(new EngagementCartPricingResult(false, [], null));
        }

        public Task<EngagementDiscountReservationResult> ReserveDiscountsAsync(
            Guid orderId,
            Guid customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            Guid paymentMethodId,
            IReadOnlyList<string> couponCodes,
            IReadOnlyList<EngagementCartPriceLine> lines,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
