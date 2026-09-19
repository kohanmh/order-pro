using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Returns;

namespace OrderPro.Modules.Ordering.Application.Returns.Commands.RecordDriverLiability;

public sealed record RecordDriverLiabilityCommand(
    Guid ActorId,
    Guid DriverId,
    Guid RouteId,
    Guid OrderLineId,
    Guid ProductId,
    int Quantity,
    long UnitPriceMinorUnits,
    string Reason,
    string Note,
    string IdempotencyKey) : ICommand<DriverLiabilityResponse>;
