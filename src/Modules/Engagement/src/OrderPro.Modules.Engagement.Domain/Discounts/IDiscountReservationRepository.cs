namespace OrderPro.Modules.Engagement.Domain.Discounts;

public interface IDiscountReservationRepository
{
    Task<DiscountReservation?> GetByKeyAsync(string key, CancellationToken cancellationToken = default);

    Task<DiscountReservation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<DiscountReservation?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken = default);

    void Insert(DiscountReservation reservation);

    void Insert(DiscountReservationEntry entry);
}
