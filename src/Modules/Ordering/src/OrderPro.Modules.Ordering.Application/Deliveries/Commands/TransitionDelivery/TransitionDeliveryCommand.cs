using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Deliveries;

namespace OrderPro.Modules.Ordering.Application.Deliveries.Commands.TransitionDelivery;

public sealed record TransitionDeliveryCommand(
    Guid AssignmentId,
    Guid DriverId,
    string Action,
    string? ProofObjectKey,
    string? ProofContentType,
    string? RecipientName,
    string? FailureReason,
    string ClientOperationId) : ICommand<DeliveryAssignmentResponse>;
