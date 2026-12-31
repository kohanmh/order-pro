using OrderPro.Modules.Engagement.Domain.DiscountReservations.DiscountReservationEntries;
namespace OrderPro.Modules.Engagement.Domain.DiscountReservations;

public interface IDiscountReservationCommandRepository : IGenericCommandRepository<DiscountReservation, Guid>
{
    Task<DiscountReservation?> GetByKeyAsync(string key, CancellationToken cancellationToken = default);

    Task<DiscountReservation?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken = default);

    void Add(DiscountReservationEntry entry);

    void Detach(DiscountReservation reservation);
}
