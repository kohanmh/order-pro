using OrderPro.Modules.Ordering.Application.Settlements.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain.RouteSettlements;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Settlements;

internal static class RouteSettlementPlanLoader
{
    public static async Task<IReadOnlyList<RouteSettlementPlanLineResponse>> LoadAsync(
        ISettlementQueryRepository repository,
        Guid routeId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<SettlementPlanRow> rows = await repository.LoadPlanRowsAsync(routeId, cancellationToken);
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
