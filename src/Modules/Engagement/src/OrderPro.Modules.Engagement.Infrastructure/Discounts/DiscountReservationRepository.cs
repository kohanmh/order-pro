using OrderPro.Modules.Engagement.Domain.DiscountReservations;
using OrderPro.Modules.Engagement.Domain.DiscountReservations.DiscountReservationEntries;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts;

internal sealed class DiscountReservationRepository(EngagementDbContext context)
    : IDiscountReservationRepository
{
    public Task<DiscountReservation?> GetByKeyAsync(
        string key,
        CancellationToken cancellationToken = default) =>
        context.DiscountReservations
            .Include(x => x.Entries)
            .SingleOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);

    public Task<DiscountReservation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.DiscountReservations
            .Include(x => x.Entries)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<DiscountReservation?> GetByOrderIdAsync(
        Guid orderId,
        CancellationToken cancellationToken = default) =>
        context.DiscountReservations
            .Include(x => x.Entries)
            .SingleOrDefaultAsync(x => x.OrderId == orderId, cancellationToken);

    public void Insert(DiscountReservation reservation) =>
        context.DiscountReservations.Add(reservation);

    public void Insert(DiscountReservationEntry entry) =>
        context.DiscountReservationEntries.Add(entry);

    public void Detach(DiscountReservation reservation)
    {
        foreach (DiscountReservationEntry entry in reservation.Entries)
        {
            context.Entry(entry).State = EntityState.Detached;
        }

        context.Entry(reservation).State = EntityState.Detached;
    }
}
