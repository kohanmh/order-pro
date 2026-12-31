using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Ordering.Application.Settlements;
using OrderPro.Modules.Ordering.Application.Settlements.Queries.Persistence;

namespace OrderPro.Modules.Ordering.Infrastructure.Settlements.Queries;

internal sealed class SettlementQueryRepository(IDapperQueryExecutor<OrderingQueryModule> executor) : ISettlementQueryRepository
{
    public Task<Guid?> FindRouteAsync(Guid routeId, CancellationToken cancellationToken) =>
        executor.ExecuteScalarAsync<Guid?>(QueryConsistency.Strong, "ordering.settlements.route", "SELECT TOP (1) Id FROM [ordering].DeliveryRoutes WHERE Id = @RouteId", new { RouteId = routeId }, cancellationToken);

    public Task<IReadOnlyList<SettlementPlanRow>> LoadPlanRowsAsync(Guid routeId, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                stop.Id AS StopId,
                stop.Status AS StopStatus,
                shipment.Id AS ShipmentId,
                shipment.Status AS ShipmentStatus,
                item.Id AS ShipmentItemId,
                item.OrderLineId,
                line.ProductId,
                item.Quantity AS LoadedQuantity,
                settlement.DeliveredQuantity AS SavedDeliveredQuantity,
                line.UnitPriceMinorUnits,
                CASE WHEN settlement.Id IS NULL THEN 0 ELSE 1 END AS HasSettlement
            FROM [ordering].RouteStops AS stop
            INNER JOIN [ordering].Shipments AS shipment ON shipment.RouteStopId = stop.Id
            INNER JOIN [ordering].ShipmentItems AS item ON item.ShipmentId = shipment.Id
            INNER JOIN [ordering].OrderLines AS line ON line.Id = item.OrderLineId
            LEFT JOIN [ordering].RouteSettlementLines AS settlement
                ON settlement.ShipmentItemId = item.Id AND settlement.RouteId = @RouteId
            WHERE stop.RouteId = @RouteId
            ORDER BY stop.Sequence, shipment.Id, item.Id
            """;
        return executor.QueryAsync<SettlementPlanRow>(QueryConsistency.Strong, "ordering.settlements.plan", sql, new { RouteId = routeId }, cancellationToken);
    }
}
