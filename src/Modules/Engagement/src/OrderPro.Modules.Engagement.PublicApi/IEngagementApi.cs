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
}

public sealed record EngagementReservationCommitResult(bool Succeeded, bool IsTerminal, string? ErrorCode);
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
