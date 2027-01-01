using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Orders;

internal sealed class DistributorVendorOrderStatusRepository(CommandRepositoryContext<OrderingDbContext> context)
    : GenericCommandRepository<DistributorVendorOrderStatus, Guid, OrderingDbContext>(context), IDistributorVendorOrderStatusRepository
{
    public Task<bool> HasProcessedEventAsync(Guid eventId, CancellationToken cancellationToken = default) =>
        ExistsRelatedAsync<DistributorTransferInboxEntry>(x => x.EventId == eventId, cancellationToken);
}