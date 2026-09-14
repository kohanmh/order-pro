using OrderPro.BuildingBlocks.Domain;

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
}
