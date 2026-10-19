using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Assistant.Application.Conversations.Commands.ResetConversation;

public sealed record ResetConversationCommand(Guid UserId, Guid CustomerId, Guid StoreId) : ICommand;
