using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Stocks.Queries;

namespace OrderPro.Modules.Inventory.Infrastructure.Distributor;

internal sealed class DistributorReservationLookup(IDapperQueryExecutor<InventoryQueryModule> executor) : IDistributorReservationLookup
{
    public async Task<bool> ExistsForOrderAsync(Guid orderId, CancellationToken cancellationToken = default) =>
        await executor.ExecuteScalarAsync<int>(QueryConsistency.Strong, "inventory.Distributor.ByOrder",
            "SELECT COUNT(1) FROM inventory.DistributorOrderReservations WHERE OrderId = @OrderId",
            new { OrderId = orderId }, cancellationToken) > 0;
    public async Task<bool> ExistsForOrderLineAsync(Guid orderLineId, CancellationToken cancellationToken = default) =>
        await executor.ExecuteScalarAsync<int>(QueryConsistency.Strong, "inventory.Distributor.ByLine",
            "SELECT COUNT(1) FROM inventory.DistributorOrderReservations WHERE OrderLineId = @OrderLineId",
            new { OrderLineId = orderLineId }, cancellationToken) > 0;
}