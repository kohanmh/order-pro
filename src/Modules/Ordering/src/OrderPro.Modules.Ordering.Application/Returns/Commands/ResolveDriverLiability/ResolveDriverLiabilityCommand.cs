using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Returns;

namespace OrderPro.Modules.Ordering.Application.Returns.Commands.ResolveDriverLiability;

public sealed record ResolveDriverLiabilityCommand(
    Guid ActorId,
    Guid LiabilityId,
    bool Waive,
    string RowVersion,
    string IdempotencyKey) : ICommand<DriverLiabilityResponse>;
