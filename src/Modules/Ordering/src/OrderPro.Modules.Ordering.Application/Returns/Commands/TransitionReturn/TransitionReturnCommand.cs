using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Returns;

namespace OrderPro.Modules.Ordering.Application.Returns.Commands.TransitionReturn;

public sealed record TransitionReturnCommand(
    Guid ActorId,
    Guid ReturnId,
    string Action,
    string RowVersion,
    string IdempotencyKey) : ICommand<ReturnStateResponse>;
