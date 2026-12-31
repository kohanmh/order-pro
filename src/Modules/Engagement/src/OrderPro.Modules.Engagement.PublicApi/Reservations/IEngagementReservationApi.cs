namespace OrderPro.Modules.Engagement.PublicApi;

public interface IEngagementReservationApi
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
