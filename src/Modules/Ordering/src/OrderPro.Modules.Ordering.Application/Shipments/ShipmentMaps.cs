using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.ProductSubstitutions;
using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.Modules.Ordering.Domain.Shipments.ShipmentAllocations;
using OrderPro.Modules.Ordering.Domain.Shipments.ShipmentItems;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Shipments;

internal static class ShipmentMaps
{
    public static ShipmentResponse Shipment(
        Domain.Shipments.Shipment shipment,
        IReadOnlyList<ShipmentItem> items,
        IReadOnlyList<ShipmentAllocation> allocations,
        bool replayed)
    {
        ILookup<Guid, ShipmentAllocation> grouped = allocations.ToLookup(x => x.ShipmentItemId);
        return new ShipmentResponse(
            shipment.Id,
            shipment.ShipmentNumber,
            shipment.OrderId,
            shipment.RouteStopId,
            shipment.WarehouseId,
            shipment.WarehouseCode,
            OrderingStatusDisplay.Shipment(shipment.Status),
            shipment.PackedAtUtc,
            shipment.ShippedAtUtc,
            shipment.DeliveredAtUtc,
            RowVersionParser.ToBase64(shipment.RowVersion),
            replayed,
            items.Select(item => Item(item, grouped[item.Id].ToArray())).ToArray());
    }

    public static ShipmentItemResponse Item(
        ShipmentItem item,
        IReadOnlyList<ShipmentAllocation> allocations) =>
        new(
            item.Id,
            item.OrderLineId,
            item.SubstitutionId,
            item.Quantity,
            item.DeliveredQuantity,
            item.ShortQuantity,
            item.DamagedQuantity,
            allocations.Select(Allocation).ToArray());

    public static ShipmentAllocationResponse Allocation(ShipmentAllocation allocation) =>
        new(
            allocation.Id,
            allocation.ReservationId,
            allocation.Quantity,
            allocation.LotNumberSnapshot,
            allocation.ExpiresAtSnapshot,
            allocation.UnitCostMinorUnitsSnapshot,
            allocation.CommittedAtUtc);

    public static ProductSubstitutionResponse Substitution(ProductSubstitution value) =>
        new(
            value.Id,
            value.OrderLineId,
            value.SubstituteProductId,
            value.Quantity,
            value.UnitPriceMinorUnits,
            OrderingStatusDisplay.Substitution(value.Status),
            value.Reason);
}
