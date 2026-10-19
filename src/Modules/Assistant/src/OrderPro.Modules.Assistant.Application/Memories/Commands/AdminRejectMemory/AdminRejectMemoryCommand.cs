using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Assistant.Application.Memories.Commands.AdminRejectMemory;

public sealed record AdminRejectMemoryCommand(Guid Id, Guid ActorUserId) : ICommand;
