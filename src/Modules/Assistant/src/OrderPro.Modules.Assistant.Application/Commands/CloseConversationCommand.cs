using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Assistant.Application.Commands;

public sealed record CloseConversationCommand(Guid Id) : ICommand;
