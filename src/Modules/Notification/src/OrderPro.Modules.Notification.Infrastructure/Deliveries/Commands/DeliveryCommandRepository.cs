using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Notification.Domain.Deliveries;
using OrderPro.Modules.Notification.Infrastructure.Database;

namespace OrderPro.Modules.Notification.Infrastructure.Deliveries;

internal sealed class DeliveryCommandRepository(CommandRepositoryContext<NotificationDbContext> session)
    : GenericCommandRepository<Delivery, Guid, NotificationDbContext>(session), IDeliveryCommandRepository
{
    public Task<Delivery?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<Delivery>(delivery => delivery.IdempotencyKey == idempotencyKey, cancellationToken);
}