using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Domain.Delivery;

public static class DeliveryErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("Delivery.IdentifiersRequired", "Delivery identifiers are required");

    public static readonly Error InvalidTransition =
        Error.Problem("Delivery.InvalidTransition", "invalid_delivery_transition");

    public static readonly Error ProofRequired =
        Error.Problem("Delivery.ProofRequired", "proof_of_delivery_required");

    public static readonly Error FailureReasonRequired =
        Error.Problem("Delivery.FailureReasonRequired", "failure_reason_required");

    public static Error NotFound(Guid assignmentId) =>
        Error.NotFound("Delivery.NotFound", $"The delivery with the identifier {assignmentId} was not found");

    public static readonly Error ClientOperationRequired =
        Error.Problem("Delivery.ClientOperationRequired", "Client operation id is required.");

    public static readonly Error InvalidAction =
        Error.Problem("Delivery.InvalidAction", "Delivery action is invalid.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Delivery.ConcurrencyConflict", "Delivery changed since it was loaded");

    public static readonly Error Conflict =
        Error.Conflict("Delivery.Conflict", "Delivery could not be saved");
}
