using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Domain.Routing;

public static class RoutingErrors
{
    public static readonly Error SlotIdentifiersRequired =
        Error.Problem("Routing.SlotIdentifiersRequired", "Slot identifiers are required");

    public static readonly Error InvalidWindow =
        Error.Problem("Routing.InvalidWindow", "Delivery window is invalid");

    public static readonly Error InvalidCapacity =
        Error.Problem("Routing.InvalidCapacity", "Capacity must be positive");

    public static readonly Error SlotFull =
        Error.Problem("Routing.SlotFull", "delivery_slot_full");

    public static readonly Error SlotHasNoReservation =
        Error.Problem("Routing.SlotHasNoReservation", "delivery_slot_has_no_reservation");

    public static readonly Error CapacityBelowReserved =
        Error.Problem("Routing.CapacityBelowReserved", "capacity_below_reserved_orders");

    public static readonly Error RouteIdentifiersRequired =
        Error.Problem("Routing.RouteIdentifiersRequired", "Route identifiers are required");

    public static readonly Error InvalidRouteNumber =
        Error.Problem("Routing.InvalidRouteNumber", "Route number is invalid");

    public static readonly Error TextTooLong =
        Error.Problem("Routing.TextTooLong", "Text is too long");

    public static readonly Error RouteNotPlanned =
        Error.Problem("Routing.RouteNotPlanned", "route_not_planned");

    public static readonly Error RouteNotDispatched =
        Error.Problem("Routing.RouteNotDispatched", "route_not_dispatched");

    public static readonly Error RouteHasPendingStops =
        Error.Problem("Routing.RouteHasPendingStops", "route_has_pending_stops");

    public static readonly Error OnlyPlannedCanCancel =
        Error.Problem("Routing.OnlyPlannedCanCancel", "only_planned_route_can_cancel");

    public static readonly Error InvalidStopIdentity =
        Error.Problem("Routing.InvalidStopIdentity", "Stop identity is invalid");

    public static readonly Error AddressRequired =
        Error.Problem("Routing.AddressRequired", "Address snapshot is required");

    public static readonly Error StopNotPending =
        Error.Problem("Routing.StopNotPending", "stop_not_pending");

    public static readonly Error RecipientAndProofRequired =
        Error.Problem("Routing.RecipientAndProofRequired", "recipient_and_proof_of_delivery_required");

    public static readonly Error InvalidCoordinates =
        Error.Problem("Routing.InvalidCoordinates", "Coordinates are invalid");

    public static readonly Error InvalidFailureReason =
        Error.Problem("Routing.InvalidFailureReason", "Failure reason is invalid");
}
