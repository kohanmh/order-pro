using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Shipments;

namespace OrderPro.Modules.Ordering.Application.Shipments.Commands.DecideSubstitution;

public sealed record DecideSubstitutionCommand(
    Guid ActorId,
    Guid SubstitutionId,
    bool Accept,
    string IdempotencyKey) : ICommand<ProductSubstitutionResponse>;
