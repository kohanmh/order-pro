using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.OrderLines;
using OrderPro.Modules.Ordering.Domain.RouteSettlements;
using OrderPro.Modules.Ordering.Domain.RouteSettlements.RouteSettlementLines;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.Modules.Ordering.Domain.Shipments.ShipmentItems;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Settlements;

internal static class SettlementRowLoader
{
    public static async Task<Result<IReadOnlyList<SettlementRow>>> LoadAsync(
        IRouteStopCommandRepository stops,
        IShipmentCommandRepository shipments,
        IOrderCommandRepository orders,
        Guid routeId,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<RouteStop> routeStops = await stops.ListByRouteAsync(routeId, cancellationToken);
        IReadOnlyList<Shipment> routeShipments = await shipments.ListByRouteStopIdsAsync(
            routeStops.Select(x => x.Id).ToArray(),
            cancellationToken);
        Dictionary<Guid, Order> orderCache = [];
        var rows = new List<SettlementRow>();
        foreach (RouteStop stop in routeStops.OrderBy(x => x.Sequence))
        {
            if (!orderCache.TryGetValue(stop.OrderId, out Order? order))
            {
                order = await orders.GetByIdAsync(stop.OrderId, cancellationToken);
                if (order is null)
                {
                    return Result.Failure<IReadOnlyList<SettlementRow>>(OrderErrors.NotFound(stop.OrderId));
                }

                orderCache[stop.OrderId] = order;
            }

            foreach (Shipment shipment in routeShipments.Where(x => x.RouteStopId == stop.Id).OrderBy(x => x.Id))
            {
                IReadOnlyList<ShipmentItem> items = await shipments.ListItemsAsync(shipment.Id, cancellationToken);
                foreach (ShipmentItem item in items.OrderBy(x => x.Id))
                {
                    OrderLine? line = order.Lines.FirstOrDefault(x => x.Id == item.OrderLineId);
                    if (line is null)
                    {
                        return Result.Failure<IReadOnlyList<SettlementRow>>(ShipmentErrors.LineNotFound);
                    }

                    rows.Add(new SettlementRow(stop, shipment, item, line));
                }
            }
        }

        return rows;
    }

    public static IReadOnlyList<RouteSettlementPlanLineResponse> Plan(
        IReadOnlyList<SettlementRow> rows,
        IReadOnlyDictionary<Guid, RouteSettlementLine> saved)
    {
        return rows.Select(row =>
        {
            saved.TryGetValue(row.Item.Id, out RouteSettlementLine? existing);
            Result<int> fallback = RouteSettlementDefaults.Delivered(row.Item.Quantity, row.Stop.Status);
            int delivered = existing?.DeliveredQuantity ?? (fallback.IsSuccess ? fallback.Value : 0);
            bool settled = existing is not null
                || row.Shipment.Status is ShipmentStatus.Delivered or ShipmentStatus.Partial;
            return new RouteSettlementPlanLineResponse(
                row.Stop.Id,
                row.Shipment.Id,
                row.Item.Id,
                row.Item.OrderLineId,
                row.Line.ProductId,
                row.Item.Quantity,
                delivered,
                row.Item.Quantity - delivered,
                row.Line.UnitPriceMinorUnits,
                settled);
        }).ToArray();
    }

    public static RouteSettlementResultResponse ToResponse(
        Guid routeId,
        IReadOnlyList<RouteSettlementLine> saved,
        IReadOnlyList<RouteSettlementPlanLineResponse> lines,
        bool alreadyComplete)
    {
        var itemIds = saved.Select(x => x.ShipmentItemId).ToHashSet();
        int settledShipments = lines.Where(x => itemIds.Contains(x.ShipmentItemId))
            .Select(x => x.ShipmentId)
            .Distinct()
            .Count();
        return new RouteSettlementResultResponse(
            routeId,
            settledShipments,
            saved.Sum(x => x.SellableReturnQuantity),
            saved.Sum(x => x.DamagedReturnQuantity),
            saved.Sum(x => x.RefusedQuantity),
            alreadyComplete,
            lines);
    }
}
