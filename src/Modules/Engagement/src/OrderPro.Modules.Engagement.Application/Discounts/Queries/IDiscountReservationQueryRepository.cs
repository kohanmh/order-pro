using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.DiscountReservations;
using OrderPro.Modules.Engagement.PublicApi;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries;

internal interface IDiscountReservationQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<EngagementStaleReservation>> ListStaleAsync(DateTime olderThanUtc, int limit,
        DateTime? afterExpiresAtUtc, Guid? afterReservationId, CancellationToken cancellationToken);
    Task<DiscountReservationSnapshot?> GetSnapshotAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> IsCommittedAsync(Guid id, Guid orderId, string commitKey, CancellationToken cancellationToken);
}

internal sealed record DiscountReservationSnapshot(Guid OrderId, DiscountReservationState State,
    DateTime ExpiresAtUtc, string? TransitionIdempotencyKey);