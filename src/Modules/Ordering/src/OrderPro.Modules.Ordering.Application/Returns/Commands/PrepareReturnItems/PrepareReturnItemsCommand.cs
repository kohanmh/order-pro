using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Returns;

namespace OrderPro.Modules.Ordering.Application.Returns.Commands.PrepareReturnItems;

public sealed record PrepareReturnItem(
    Guid OrderLineId,
    int Quantity,
    string Condition,
    string Resolution,
    string LotNumber,
    string Notes);

public sealed record PrepareReturnItemsCommand(
    Guid ActorId,
    Guid ReturnId,
    IReadOnlyList<PrepareReturnItem> Items,
    string IdempotencyKey) : ICommand<PrepareReturnItemsResponse>;
