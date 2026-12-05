using OrderPro.Modules.Ordering.Domain.RouteSettlements;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.Modules.Ordering.Domain.Shipments;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Settlements;

internal static class RouteSettlementPlanLoader
{
    public static async Task<IReadOnlyList<RouteSettlementPlanLineResponse>> LoadAsync(
        DbConnection connection,
        Guid routeId,
        CancellationToken cancellationToken = default)
    {
        const string sql =
            """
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

        List<SettlementPlanRow> rows = (await connection.QueryAsync<SettlementPlanRow>(new CommandDefinition(
            sql,
            new { RouteId = routeId }, cancellationToken: cancellationToken))).AsList();
        var lines = new List<RouteSettlementPlanLineResponse>(rows.Count);
        foreach (SettlementPlanRow row in rows)
        {
            _ = Enum.TryParse(row.StopStatus, true, out RouteStopStatus stopStatus);
            Result<int> fallback = RouteSettlementDefaults.Delivered(row.LoadedQuantity, stopStatus);
            int delivered = row.SavedDeliveredQuantity ?? (fallback.IsSuccess ? fallback.Value : 0);
            bool settled = row.HasSettlement
                || string.Equals(row.ShipmentStatus, nameof(ShipmentStatus.Delivered), StringComparison.Ordinal)
                || string.Equals(row.ShipmentStatus, nameof(ShipmentStatus.Partial), StringComparison.Ordinal);
            lines.Add(new RouteSettlementPlanLineResponse(
                row.StopId,
                row.ShipmentId,
                row.ShipmentItemId,
                row.OrderLineId,
                row.ProductId,
                row.LoadedQuantity,
                delivered,
                row.LoadedQuantity - delivered,
                row.UnitPriceMinorUnits,
                settled));
        }

        return lines;
    }
}
