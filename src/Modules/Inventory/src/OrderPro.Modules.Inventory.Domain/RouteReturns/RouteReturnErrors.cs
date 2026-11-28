using OrderPro.BuildingBlocks.Domain;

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
