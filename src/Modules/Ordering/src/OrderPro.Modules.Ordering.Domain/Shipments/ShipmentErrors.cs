
using OrderPro.Modules.Ordering.Domain.Orders;

namespace OrderPro.Modules.Ordering.Domain.Shipments;

public static class ShipmentErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("Shipments.IdentifiersRequired", "Shipment identifiers are required");

    public static readonly Error InvalidText =
        Error.Problem("Shipments.InvalidText", "Shipment text is invalid");

    public static readonly Error NotReadyToPack =
        Error.Problem("Shipments.NotReadyToPack", "shipment_not_ready_to_pack");

    public static readonly Error NotReadyToShip =
        Error.Problem("Shipments.NotReadyToShip", "shipment_not_ready_to_ship");

    public static readonly Error NotShipped =
        Error.Problem("Shipments.NotShipped", "shipment_not_shipped");

    public static readonly Error CannotCancel =
        Error.Problem("Shipments.CannotCancel", "shipment_cannot_cancel");

    public static readonly Error InvalidQuantity =
        Error.Problem("Shipments.InvalidQuantity", "Quantity must be positive");

    public static readonly Error NegativePrice =
        Error.Problem("Shipments.NegativePrice", "Unit price cannot be negative");

    public static readonly Error AlreadyDecided =
        Error.Problem("Shipments.AlreadyDecided", "substitution_already_decided");

    public static readonly Error OutcomeInconsistent =
        Error.Problem("Shipments.OutcomeInconsistent", "shipment_outcome_inconsistent");

    public static readonly Error OutcomeAlreadyRecorded =
        Error.Problem("Shipments.OutcomeAlreadyRecorded", "shipment_outcome_already_recorded");

    public static readonly Error NegativeCost =
        Error.Problem("Shipments.NegativeCost", "Unit cost cannot be negative");

    public static Error NotFound(Guid shipmentId) =>
        Error.NotFound("Shipments.NotFound", $"The shipment with the identifier {shipmentId} was not found");

    public static Error ItemNotFound(Guid shipmentItemId) =>
        Error.NotFound("Shipments.ItemNotFound", $"The shipment item with the identifier {shipmentItemId} was not found");

    public static Error SubstitutionNotFound(Guid id) =>
        Error.NotFound("Shipments.SubstitutionNotFound", $"The substitution with the identifier {id} was not found");

    public static readonly Error RouteStopOrderMismatch =
        Error.Problem("Shipments.RouteStopOrderMismatch", "route_stop_order_mismatch");

    public static readonly Error LineNotFound =
        Error.NotFound("Shipments.LineNotFound", "Order line was not found.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Shipments.ConcurrencyConflict", "Shipment changed since it was loaded");

    public static readonly Error Conflict =
        Error.Conflict("Shipments.Conflict", "Shipment could not be saved");

    public static readonly Error ItemsRequired =
        Error.Problem("Shipments.ItemsRequired", "Shipment requires 1 to 500 items.");

    public static readonly Error AllocationsInsufficient =
        Error.Problem("Shipments.AllocationsInsufficient", "Shipment allocations are insufficient.");

    public static readonly Error DuplicateLines =
        Error.Problem("Shipments.DuplicateLines", "Shipment lines must be unique.");

    public static readonly Error SubstitutionNotAccepted =
        Error.Problem("Shipments.SubstitutionNotAccepted", "substitution_not_accepted");

    public static readonly Error HasExceptions =
        Error.Problem("Shipments.HasExceptions", "shipment_has_exceptions");

    public static readonly Error InvalidAction =
        Error.Problem("Shipments.InvalidAction", "Shipment action is invalid.");

    public static readonly Error OutcomesRequired =
        Error.Problem("Shipments.OutcomesRequired", "One outcome per shipment item is required.");
}
