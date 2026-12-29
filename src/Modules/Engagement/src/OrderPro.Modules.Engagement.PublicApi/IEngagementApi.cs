namespace OrderPro.Modules.Engagement.PublicApi;

public interface IEngagementApi
{
    Task<IReadOnlyList<EngagementStaleReservation>> ListStaleReservationsAsync(
        DateTime olderThanUtc,
        int limit,
        DateTime? afterExpiresAtUtc = null,
        Guid? afterReservationId = null,
        CancellationToken cancellationToken = default);

    Task<EngagementReservationCommitResult> ReleaseReservationAsync(
        Guid reservationId,
        Guid orderId,
        CancellationToken cancellationToken = default);

    Task<EngagementReservationCommitResult> CommitReservationAsync(
        Guid reservationId,
        Guid orderId,
        CancellationToken cancellationToken = default);

    Task<bool> IsReservationCommittedAsync(
        Guid reservationId,
        Guid orderId,
        CancellationToken cancellationToken = default);

    Task<EngagementReservationRecoveryStatus> GetReservationRecoveryStatusAsync(
        Guid reservationId,
        Guid orderId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EngagementPricePreviewResult>> PreviewProductPricesAsync(
        IReadOnlyList<EngagementPricePreviewItem> items,
        Guid? customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        Guid? vendorId = null,
        CancellationToken cancellationToken = default);

    async Task<EngagementPricePreviewBatch> TryPreviewProductPricesAsync(
        IReadOnlyList<EngagementPricePreviewItem> items,
        Guid? customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        Guid? vendorId = null,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<EngagementPricePreviewResult> preview = await PreviewProductPricesAsync(
            items,
            customerId,
            customerCategoryIds,
            storeCategoryIds,
            vendorId,
            cancellationToken);
        return new EngagementPricePreviewBatch(true, preview);
    }

    Task<EngagementCartPricingResult> PriceCartAsync(
        Guid? customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        IReadOnlyList<string> couponCodes,
        IReadOnlyList<EngagementCartPriceLine> previewLines,
        IReadOnlyList<EngagementCartPriceLine> quoteLines,
        Guid? paymentMethodId = null,
        CancellationToken cancellationToken = default);

    Task<EngagementCartPricingResult> PreviewCartPricesAsync(
        Guid? customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        IReadOnlyList<EngagementCartPriceLine> lines,
        CancellationToken cancellationToken = default);

    Task<EngagementCartPricingResult> QuoteCartAsync(
        Guid customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        IReadOnlyList<string> couponCodes,
        IReadOnlyList<EngagementCartPriceLine> lines,
        Guid? paymentMethodId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// In-process discount reserve for checkout (same contract as HTTP /discounts/reserve).
    /// </summary>
    Task<EngagementDiscountReservationResult> ReserveDiscountsAsync(
        Guid orderId,
        Guid customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        Guid paymentMethodId,
        IReadOnlyList<string> couponCodes,
        IReadOnlyList<EngagementCartPriceLine> lines,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// In-process amazing-candidates pool (same contract as HTTP amazing-candidates).
    /// </summary>
    Task<EngagementAmazingCandidatesResult> GetAmazingProductCandidatesAsync(
        Guid customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        IReadOnlyList<string> couponCodes,
        Guid? storeId = null,
        Guid? vendorBranchId = null,
        int page = 1,
        int pageSize = 100,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(EngagementAmazingCandidatesResult.Failed());

    /// <summary>
    /// In-process multi-scenario quote (same contract as HTTP quote-alternatives).
    /// </summary>
    Task<EngagementQuoteAlternativesResult> QuoteCartAlternativesAsync(
        Guid customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        IReadOnlyList<string> couponCodes,
        IReadOnlyList<EngagementQuoteAlternative> alternatives,
        Guid? paymentMethodId = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(EngagementQuoteAlternativesResult.Failed());

    /// <summary>
    /// Same quote as <see cref="QuoteCartAlternativesAsync"/> with a frozen evaluation clock
    /// so batched suggestion quotes share one discount-rule timestamp.
    /// </summary>
    Task<EngagementQuoteAlternativesResult> QuoteCartAlternativesAtAsync(
        Guid customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        IReadOnlyList<string> couponCodes,
        IReadOnlyList<EngagementQuoteAlternative> alternatives,
        DateTime evaluationTimeUtc,
        Guid? paymentMethodId = null,
        CancellationToken cancellationToken = default) =>
        QuoteCartAlternativesAsync(
            customerId,
            customerCategoryIds,
            storeCategoryIds,
            couponCodes,
            alternatives,
            paymentMethodId,
            cancellationToken);
}

public sealed record EngagementReservationCommitResult(bool Succeeded, bool IsTerminal, string? ErrorCode);

public sealed record EngagementDiscountReservationResult(
    bool Succeeded,
    string? ErrorCode,
    Guid ReservationId,
    Guid OrderId,
    string State,
    DateTime ExpiresAtUtc,
    bool Replayed,
    EngagementCartQuote? Quote)
{
    public static EngagementDiscountReservationResult Failed(string? errorCode) =>
        new(false, errorCode, Guid.Empty, Guid.Empty, string.Empty, default, false, null);
}
public sealed record EngagementStaleReservation(Guid ReservationId, Guid OrderId, DateTime ExpiresAtUtc);
public enum EngagementReservationRecoveryState
{
    Missing,
    OrderMismatch,
    Reserved,
    Expired,
    Committed,
    Released,
    IdempotencyConflict
}

public sealed record EngagementReservationRecoveryStatus(
    EngagementReservationRecoveryState State,
    DateTime? ExpiresAtUtc = null);
