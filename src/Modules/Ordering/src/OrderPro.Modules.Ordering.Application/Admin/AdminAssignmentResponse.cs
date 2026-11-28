

namespace OrderPro.Modules.Ordering.Application.Admin;

public sealed record AdminAssignmentResponse(
    Guid Id,
    Guid OrderId,
    Guid DriverId,
    string Status,
    DateTime AssignedAtUtc,
    string? ProofObjectKey,
    string? ProofContentType,
    string? RecipientName,
    string? FailureReason);
