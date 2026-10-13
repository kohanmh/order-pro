namespace OrderPro.Modules.Notification.Domain.Deliveries;

public interface IDeliveryRepository
{
    Task<Delivery?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Delivery>> ClaimDueAsync(int take, DateTime now, CancellationToken cancellationToken = default);
    void Insert(Delivery delivery);
}
