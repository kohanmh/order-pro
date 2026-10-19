using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Assistant.Application.Memories.Commands.UpdateMemory;

public sealed record UpdateMemoryCommand(
    Guid Id,
    Guid ActorUserId,
    Guid CustomerId,
    Guid StoreId,
    string Content) : ICommand;
