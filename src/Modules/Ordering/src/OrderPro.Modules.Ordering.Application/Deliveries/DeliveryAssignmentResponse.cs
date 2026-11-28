

namespace OrderPro.Modules.Ordering.Application.Deliveries;

public sealed record DeliveryAssignmentResponse(
    Guid Id,
    Guid OrderId,
    string Status,
    string? ProofObjectKey,
    string? FailureReason);
