using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Assistant.Application.Memories.Commands.AdminConfirmMemory;

public sealed record AdminConfirmMemoryCommand(Guid Id, Guid ActorUserId) : ICommand;
