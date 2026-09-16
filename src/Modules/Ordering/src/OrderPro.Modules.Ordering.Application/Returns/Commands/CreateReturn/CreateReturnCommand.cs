using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Returns;

namespace OrderPro.Modules.Ordering.Application.Returns.Commands.CreateReturn;

public sealed record CreateReturnLine(Guid OrderLineId, int Quantity, string Reason, string Resolution);

public sealed record CreateReturnCommand(
    Guid ActorId,
    Guid OrderId,
    IReadOnlyList<CreateReturnLine> Lines,
    string IdempotencyKey) : ICommand<ReturnStateResponse>;
