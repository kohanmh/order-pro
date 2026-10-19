using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Assistant.Application.Memories.Commands.ConfirmMemory;

public sealed record ConfirmMemoryCommand(
    Guid Id,
    Guid ActorUserId,
    Guid CustomerId,
    Guid StoreId,
    string? ValueHash) : ICommand;
