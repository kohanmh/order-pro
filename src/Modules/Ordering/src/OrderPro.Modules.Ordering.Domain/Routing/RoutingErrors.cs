using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Domain.Routing;

public static class RoutingErrors
{
    public static readonly Error SlotIdentifiersRequired =
        Error.Problem("Routing.SlotIdentifiersRequired", "Slot identifiers are required");

    public static readonly Error InvalidWindow =
        Error.Problem("Routing.InvalidWindow", "Delivery window is invalid");

    public static readonly Error InvalidDatePeriod =
        Error.Problem("Routing.InvalidDatePeriod", "Date period is invalid");

    public static readonly Error RangeRequiresBounds =
        Error.Problem("Routing.RangeRequiresBounds", "Range period requires from and to dates");

    public static readonly Error InvalidDateRange =
        Error.Problem("Routing.InvalidDateRange", "From date cannot be after to date");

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

    public static readonly Error RouteNumberAlreadyExists =
        Error.Conflict("Routing.RouteNumberAlreadyExists", "Route number already exists");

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

    public static Error SlotNotFound(Guid id) =>
        Error.NotFound("Routing.SlotNotFound", $"The delivery slot with the identifier {id} was not found");

    public static Error RouteNotFound(Guid id) =>
        Error.NotFound("Routing.RouteNotFound", $"The route with the identifier {id} was not found");

    public static Error StopNotFound(Guid id) =>
        Error.NotFound("Routing.StopNotFound", $"The route stop with the identifier {id} was not found");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Routing.ConcurrencyConflict", "Route changed since it was loaded");

    public static readonly Error Conflict =
        Error.Conflict("Routing.Conflict", "Routing operation could not be saved");

    public static readonly Error InvalidStops =
        Error.Problem("Routing.InvalidStops", "Route stops are invalid.");

    public static readonly Error InvalidSequences =
        Error.Problem("Routing.InvalidSequences", "Route stop sequences are invalid.");

    public static readonly Error SequenceConflict =
        Error.Problem("Routing.SequenceConflict", "route_sequence_conflict");

    public static readonly Error OrderNotLoadable =
        Error.Problem("Routing.OrderNotLoadable", "order_not_loadable");

    public static readonly Error OrderBranchNotLoadable =
        Error.Problem("Routing.OrderBranchNotLoadable", "order_branch_not_loadable");

    public static readonly Error AddressSnapshotMissing =
        Error.Problem("Routing.AddressSnapshotMissing", "delivery_address_snapshot_missing");

    public static readonly Error OrderAlreadyOnRoute =
        Error.Problem("Routing.OrderAlreadyOnRoute", "order_already_on_route");

    public static Error OrderAlreadyOnRouteNumber(string routeNumber) =>
        Error.Problem("Routing.OrderAlreadyOnRoute", $"order_already_on_route:{routeNumber}");

    public static readonly Error RouteHasNoStops =
        Error.Problem("Routing.RouteHasNoStops", "route_has_no_stops");

    public static readonly Error DispatchForbidden =
        Error.Failure("Routing.DispatchForbidden", "route_dispatch_forbidden");

    public static readonly Error InvalidAction =
        Error.Problem("Routing.InvalidAction", "Route action is invalid.");

    public static readonly Error InvalidStopAction =
        Error.Problem("Routing.InvalidStopAction", "Stop action is invalid.");

    public static readonly Error StopHasOutcome =
        Error.Problem("Routing.StopHasOutcome", "route_stop_has_outcome");

    public static readonly Error TooManyStops =
        Error.Problem("Routing.TooManyStops", "Route stops are invalid.");
}
