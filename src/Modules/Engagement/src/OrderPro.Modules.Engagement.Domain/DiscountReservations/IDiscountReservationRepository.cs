using OrderPro.Modules.Engagement.Domain.DiscountReservations.DiscountReservationEntries;
namespace OrderPro.Modules.Engagement.Domain.DiscountReservations;

public interface IDiscountReservationRepository
{
    Task<DiscountReservation?> GetByKeyAsync(string key, CancellationToken cancellationToken = default);

    Task<DiscountReservation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<DiscountReservation?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken = default);

    void Insert(DiscountReservation reservation);

    void Insert(DiscountReservationEntry entry);

    void Detach(DiscountReservation reservation);
}
