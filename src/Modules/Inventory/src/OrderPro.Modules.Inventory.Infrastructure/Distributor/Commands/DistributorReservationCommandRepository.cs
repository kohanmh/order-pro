using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Inventory.Domain.Distributor;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.Infrastructure.Distributor;

internal sealed class DistributorReservationCommandRepository(CommandRepositoryContext<InventoryDbContext> context)
    : GenericCommandRepository<DistributorOrderReservation, Guid, InventoryDbContext>(context), IDistributorReservationCommandRepository
{
    public Task<bool> ExistsForOrderAsync(Guid orderId, CancellationToken cancellationToken) =>
        ExistsAsync(x => x.OrderId == orderId, cancellationToken);

    public Task<bool> ExistsForOrderLineAsync(Guid orderLineId, CancellationToken cancellationToken) =>
        ExistsAsync(x => x.Id == orderLineId, cancellationToken);
}