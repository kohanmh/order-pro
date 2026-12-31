using OrderPro.Modules.Engagement.PublicApi;

namespace OrderPro.Modules.Assistant.UnitTests.Fakes;

internal sealed class FakeEngagementApi : IEngagementPricingApi, IEngagementReservationApi
{
    public Func<EngagementPricePreviewItem, EngagementPricePreviewResult?>? PreviewFor { get; init; }

    public int PreviewProductPricesCalls { get; private set; }

    public Task<IReadOnlyList<EngagementStaleReservation>> ListStaleReservationsAsync(
        DateTime olderThanUtc,
        int limit,
        DateTime? afterExpiresAtUtc = null,
        Guid? afterReservationId = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<EngagementStaleReservation>>([]);

    public Task<EngagementReservationCommitResult> ReleaseReservationAsync(
        Guid reservationId,
        Guid orderId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new EngagementReservationCommitResult(true, true, null));

    public Task<EngagementReservationCommitResult> CommitReservationAsync(
        Guid reservationId,
        Guid orderId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new EngagementReservationCommitResult(true, true, null));

    public Task<bool> IsReservationCommittedAsync(
        Guid reservationId,
        Guid orderId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(false);

    public Task<EngagementReservationRecoveryStatus> GetReservationRecoveryStatusAsync(
        Guid reservationId,
        Guid orderId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new EngagementReservationRecoveryStatus(EngagementReservationRecoveryState.Missing));

    public Task<IReadOnlyList<EngagementPricePreviewResult>> PreviewProductPricesAsync(
        IReadOnlyList<EngagementPricePreviewItem> items,
        Guid? customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        Guid? vendorId = null,
        CancellationToken cancellationToken = default)
    {
        PreviewProductPricesCalls++;
        IReadOnlyList<EngagementPricePreviewItem> rows = items ?? [];
        return Task.FromResult<IReadOnlyList<EngagementPricePreviewResult>>(
        [
            .. rows.Select(item =>
            {
                EngagementPricePreviewResult? custom = PreviewFor?.Invoke(item);
                if (custom is not null)
                {
                    return custom;
                }

                return new EngagementPricePreviewResult(
                    item.ProductId,
                    HasDiscount: false,
                    FinalUnitPrice: item.UnitPrice,
                    DiscountPercent: 0m);
            })
        ]);
    }

    public Task<EngagementCartPricingResult> PriceCartAsync(
        Guid? customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        IReadOnlyList<string> couponCodes,
        IReadOnlyList<EngagementCartPriceLine> previewLines,
        IReadOnlyList<EngagementCartPriceLine> quoteLines,
        Guid? paymentMethodId = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new EngagementCartPricingResult(true, [], null));

    public Task<EngagementCartPricingResult> PreviewCartPricesAsync(
        Guid? customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        IReadOnlyList<EngagementCartPriceLine> lines,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new EngagementCartPricingResult(true, [], null));

    public Task<EngagementCartPricingResult> QuoteCartAsync(
        Guid customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        IReadOnlyList<string> couponCodes,
        IReadOnlyList<EngagementCartPriceLine> lines,
        Guid? paymentMethodId = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new EngagementCartPricingResult(true, [], null));

    public Task<EngagementDiscountReservationResult> ReserveDiscountsAsync(
        Guid orderId,
        Guid customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        Guid paymentMethodId,
        IReadOnlyList<string> couponCodes,
        IReadOnlyList<EngagementCartPriceLine> lines,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(EngagementDiscountReservationResult.Failed("not_used"));
}
