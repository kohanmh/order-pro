using OrderPro.Modules.Engagement.Domain.PromotionReservations;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.Infrastructure.Promotions;

internal sealed class PromotionReservationRepository(EngagementDbContext context)
    : IPromotionReservationRepository
{
    public Task<PromotionReservation?> GetByKeyAsync(
        string key,
        CancellationToken cancellationToken = default) =>
        context.PromotionReservations.SingleOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);

    public Task<PromotionReservation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.PromotionReservations.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    public void Insert(PromotionReservation reservation) =>
        context.PromotionReservations.Add(reservation);
}
