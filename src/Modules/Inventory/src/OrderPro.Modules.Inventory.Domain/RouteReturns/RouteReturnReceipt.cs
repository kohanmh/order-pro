using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Domain.RouteReturns;

public static class RouteReturnErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("RouteReturns.IdentifiersRequired", "Route-return identifiers are required");

    public static readonly Error InvalidQuantity =
        Error.Problem("RouteReturns.InvalidQuantity", "Route-return quantities are invalid");

    public static readonly Error InvalidText =
        Error.Problem("RouteReturns.InvalidText", "Route-return text is invalid");

    public static readonly Error RequiresCommittedReservation =
        Error.Problem("RouteReturns.RequiresCommittedReservation", "route_return_requires_committed_reservation");

    public static readonly Error OriginalLotNotFound =
        Error.Problem("RouteReturns.OriginalLotNotFound", "route_return_original_lot_not_found");

    public static readonly Error ExceedsAllocation =
        Error.Problem("RouteReturns.ExceedsAllocation", "route_return_exceeds_committed_lot_allocation");

    public static readonly Error StockLotMismatch =
        Error.Problem("RouteReturns.StockLotMismatch", "route_return_stock_lot_mismatch");

    public static readonly Error DamagedLotNotQuarantined =
        Error.Problem("RouteReturns.DamagedLotNotQuarantined", "route_return_damaged_lot_not_quarantined");

    public static readonly Error RouteNotFound =
        Error.NotFound("RouteReturns.RouteNotFound", "Delivery route was not found.");

    public static readonly Error ShipmentItemNotFound =
        Error.NotFound("RouteReturns.ShipmentItemNotFound", "Shipment item was not found.");

    public static readonly Error RouteShipmentMismatch =
        Error.Problem("RouteReturns.RouteShipmentMismatch", "route_does_not_own_shipment_item");

    public static readonly Error NotDelivered =
        Error.Problem("RouteReturns.NotDelivered", "shipment_item_not_delivered");

    public static readonly Error ReservationOrderMismatch =
        Error.Problem("RouteReturns.ReservationOrderMismatch", "reservation_does_not_match_shipment_order_line");

    public static readonly Error LotSnapshotRejected =
        Error.Problem("RouteReturns.LotSnapshotRejected", "lot_snapshot_does_not_match_allocation");
}

public sealed class RouteReturnReceipt : Entity
{
    private RouteReturnReceipt()
    {
    }

    public Guid Id { get; private set; }
    public Guid RouteId { get; private set; }
    public Guid ShipmentItemId { get; private set; }
    public Guid ReservationId { get; private set; }
    public Guid OriginalLotId { get; private set; }
    public decimal SellableQuantity { get; private set; }
    public decimal DamagedQuantity { get; private set; }
    public string IdempotencyKey { get; private set; } = string.Empty;
    public string RequestFingerprint { get; private set; } = string.Empty;
    public Guid ActorId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public StockReservation Reservation { get; private set; } = null!;
    public InventoryLot OriginalLot { get; private set; } = null!;

    public static Result<RouteReturnReceipt> Record(
        Guid routeId,
        Guid shipmentItemId,
        Guid reservationId,
        Guid originalLotId,
        decimal sellable,
        decimal damaged,
        string key,
        string fingerprint,
        Guid actorId,
        DateTime now)
    {
        if (routeId == Guid.Empty
            || shipmentItemId == Guid.Empty
            || reservationId == Guid.Empty
            || originalLotId == Guid.Empty
            || actorId == Guid.Empty)
        {
            return Result.Failure<RouteReturnReceipt>(RouteReturnErrors.IdentifiersRequired);
        }

        if (sellable < 0 || damaged < 0 || sellable + damaged <= 0)
        {
            return Result.Failure<RouteReturnReceipt>(RouteReturnErrors.InvalidQuantity);
        }

        Result<string> idempotencyKey = InventoryText.Required(key, 160, RouteReturnErrors.InvalidText);
        if (idempotencyKey.IsFailure)
        {
            return Result.Failure<RouteReturnReceipt>(idempotencyKey.Error);
        }

        Result<string> requestFingerprint = InventoryText.Required(fingerprint, 64, RouteReturnErrors.InvalidText);
        if (requestFingerprint.IsFailure)
        {
            return Result.Failure<RouteReturnReceipt>(requestFingerprint.Error);
        }

        return new RouteReturnReceipt
        {
            Id = Guid.NewGuid(),
            RouteId = routeId,
            ShipmentItemId = shipmentItemId,
            ReservationId = reservationId,
            OriginalLotId = originalLotId,
            SellableQuantity = InventoryQuantity.Money(sellable),
            DamagedQuantity = InventoryQuantity.Money(damaged),
            IdempotencyKey = idempotencyKey.Value,
            RequestFingerprint = requestFingerprint.Value,
            ActorId = actorId,
            CreatedAtUtc = now
        };
    }
}
