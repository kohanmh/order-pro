using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Assistant.Application.Conversations.Commands.CloseConversation;

public sealed record CloseConversationCommand(Guid Id) : ICommand;
