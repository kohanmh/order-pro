using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Ordering.Domain.Orders;
using Quartz;

namespace OrderPro.Modules.Ordering.Infrastructure.Outbox;

[DisallowConcurrentExecution]
internal sealed class ReconcileDiscountReservationsJob(
    IEngagementReservationApi engagement,
    IOrderCommandRepository orders,
    IDateTimeProvider clock,
    ILogger<ReconcileDiscountReservationsJob> logger) : IJob
{
    public async Task Execute(IJobExecutionContext context)
        => await ReconcileAsync(context.CancellationToken);

    internal async Task ReconcileAsync(CancellationToken cancellationToken)
    {
        // A persisted order may still be waiting for its outbox commit. Only
        // reservations with no order after a generous grace period are released.
        DateTime cutoff = clock.UtcNow.AddDays(-1);
        DateTime? afterExpiresAtUtc = null;
        Guid? afterReservationId = null;
        IReadOnlyList<EngagementStaleReservation> stale;
        do
        {
            stale = await engagement.ListStaleReservationsAsync(
                cutoff, 100, afterExpiresAtUtc, afterReservationId, cancellationToken);
            foreach (EngagementStaleReservation reservation in stale)
            {
                if (await orders.ExistsAsync(reservation.OrderId, cancellationToken))
                {
                    continue;
                }

                EngagementReservationCommitResult release = await engagement.ReleaseReservationAsync(
                    reservation.ReservationId, reservation.OrderId, cancellationToken);
                if (!release.Succeeded)
                {
                    logger.LogWarning(
                        "Discount reservation {ReservationId} for absent order {OrderId} could not be released: {ErrorCode}",
                        reservation.ReservationId, reservation.OrderId, release.ErrorCode);
                }
            }

            if (stale.Count > 0)
            {
                EngagementStaleReservation last = stale[^1];
                afterExpiresAtUtc = last.ExpiresAtUtc;
                afterReservationId = last.ReservationId;
            }
        }
        while (stale.Count == 100);
    }
}
