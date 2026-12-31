using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Engagement.Domain.DiscountReservations;
using OrderPro.Modules.Engagement.Domain.DiscountReservations.DiscountReservationEntries;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts;

internal sealed class DiscountReservationCommandRepository(CommandRepositoryContext<EngagementDbContext> session)
    : GenericCommandRepository<DiscountReservation, Guid, EngagementDbContext>(session), IDiscountReservationCommandRepository
{
    public Task<DiscountReservation?> GetByKeyAsync(string key, CancellationToken cancellationToken = default) =>
        LoadSingleWithAsync(x => x.IdempotencyKey == key, cancellationToken, x => x.Entries);

    public override Task<DiscountReservation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        LoadSingleWithAsync(x => x.Id == id, cancellationToken, x => x.Entries);

    public Task<DiscountReservation?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken = default) =>
        LoadSingleWithAsync(x => x.OrderId == orderId, cancellationToken, x => x.Entries);

    public void Add(DiscountReservationEntry entry) => AddRelated(entry);

    public void Detach(DiscountReservation reservation)
    {
        foreach (DiscountReservationEntry entry in reservation.Entries)
        {
            DetachRelated(entry);
        }
        DetachRelated(reservation);
    }
}