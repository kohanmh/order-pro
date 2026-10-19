using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Assistant.Application.Conversations.Commands.ResetMobileConversation;

public sealed record ResetMobileConversationCommand(Guid UserId, Guid ConversationId) : ICommand;
