using OrderPro.Modules.Ordering.Application.Shipments.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Shipments;

namespace OrderPro.Modules.Ordering.Application.Shipments.Queries;

internal static class ShipmentReadComposer
{
    public static async Task<IReadOnlyList<ShipmentResponse>> LoadAsync(
        IShipmentsQueryRepository repository,
        IReadOnlyList<ShipmentRow> shipments,
        CancellationToken cancellationToken = default)
    {
        if (shipments.Count == 0)
        {
            return [];
        }

        Guid[] shipmentIds = shipments.Select(x => x.Id).ToArray();
        IReadOnlyList<ItemRow> items = await repository.LoadItemsAsync(shipmentIds, cancellationToken);
        Guid[] itemIds = items.Select(x => x.Id).ToArray();
        IReadOnlyList<AllocationRow> allocations = [];
        if (itemIds.Length > 0)
        {
            allocations = await repository.LoadAllocationsAsync(itemIds, cancellationToken);
        }

        ILookup<Guid, ItemRow> itemsByShipment = items.ToLookup(x => x.ShipmentId);
        ILookup<Guid, AllocationRow> allocationsByItem = allocations.ToLookup(x => x.ShipmentItemId);

        return shipments.Select(shipment => new ShipmentResponse(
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
            false,
            itemsByShipment[shipment.Id].Select(item => new ShipmentItemResponse(
                item.Id,
                item.OrderLineId,
                item.SubstitutionId,
                item.Quantity,
                item.DeliveredQuantity,
                item.ShortQuantity,
                item.DamagedQuantity,
                allocationsByItem[item.Id].Select(allocation => new ShipmentAllocationResponse(
                    allocation.Id,
                    allocation.ReservationId,
                    allocation.Quantity,
                    allocation.LotNumberSnapshot,
                    allocation.ExpiresAtSnapshot.HasValue
                        ? DateOnly.FromDateTime(allocation.ExpiresAtSnapshot.Value)
                        : null,
                    allocation.UnitCostMinorUnitsSnapshot,
                    allocation.CommittedAtUtc)).ToArray())).ToArray())).ToArray();
    }
}

internal sealed record ShipmentRow(
    Guid Id,
    string ShipmentNumber,
    Guid OrderId,
    Guid? RouteStopId,
    Guid? WarehouseId,
    string WarehouseCode,
    string Status,
    DateTime? PackedAtUtc,
    DateTime? ShippedAtUtc,
    DateTime? DeliveredAtUtc,
    byte[] RowVersion);

internal sealed record ItemRow(
    Guid Id,
    Guid ShipmentId,
    Guid OrderLineId,
    Guid? SubstitutionId,
    int Quantity,
    int DeliveredQuantity,
    int ShortQuantity,
    int DamagedQuantity);

internal sealed record AllocationRow(
    Guid Id,
    Guid ShipmentItemId,
    Guid ReservationId,
    decimal Quantity,
    string LotNumberSnapshot,
    DateTime? ExpiresAtSnapshot,
    long UnitCostMinorUnitsSnapshot,
    DateTime? CommittedAtUtc);
