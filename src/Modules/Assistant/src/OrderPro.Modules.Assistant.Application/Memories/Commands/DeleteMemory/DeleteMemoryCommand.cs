using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Assistant.Application.Memories.Commands.DeleteMemory;

public sealed record DeleteMemoryCommand(Guid Id, Guid ActorUserId, Guid CustomerId, Guid StoreId) : ICommand;
