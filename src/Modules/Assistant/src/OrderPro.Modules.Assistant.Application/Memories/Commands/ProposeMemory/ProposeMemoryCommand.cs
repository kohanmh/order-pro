using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Assistant.Application.Memories.Commands.ProposeMemory;

public sealed record ProposeMemoryCommand(
    Guid UserId,
    Guid CustomerId,
    Guid StoreId,
    string Category,
    string Content) : ICommand<Guid>;
