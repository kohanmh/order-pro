using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Ordering.Domain.DeliveryAssignments.DeliveryStatusHistories;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Delivery;

internal sealed class DeliveryStatusHistoryCommandRepository(CommandRepositoryContext<OrderingDbContext> context) : GenericCommandRepository<DeliveryStatusHistory, Guid, OrderingDbContext>(context), IDeliveryStatusHistoryCommandRepository
{
    public Task<DeliveryStatusHistory?> GetByOperationAsync(
        string clientOperationId,
        CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<DeliveryStatusHistory>(x => x.ClientOperationId == clientOperationId, cancellationToken, tracked: false);

}
