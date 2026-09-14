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
}
