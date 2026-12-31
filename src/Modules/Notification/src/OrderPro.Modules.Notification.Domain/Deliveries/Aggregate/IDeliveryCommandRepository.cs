using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Notification.Domain.Deliveries;

public interface IDeliveryCommandRepository : IGenericCommandRepository<Delivery, Guid>
{
    Task<Delivery?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default);
}