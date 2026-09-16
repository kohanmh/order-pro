using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Shipments;

namespace OrderPro.Modules.Ordering.Application.Shipments.Commands.TransitionShipment;

public sealed record ShipmentOutcomeInput(
    Guid ShipmentItemId,
    int DeliveredQuantity,
    int ShortQuantity,
    int DamagedQuantity,
    string? ExceptionDescription);

public sealed record TransitionShipmentCommand(
    Guid ActorId,
    Guid ShipmentId,
    string Action,
    string RowVersion,
    string IdempotencyKey,
    IReadOnlyList<ShipmentOutcomeInput>? Outcomes) : ICommand<ShipmentResponse>;
