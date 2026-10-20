using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Assistant.Application.Conversations.Commands.OpenMobileConversation;

public sealed record MobileConversationResponse(
    Guid Id,
    Guid CustomerId,
    Guid StoreId,
    string Title,
    bool IsActive,
    string? PendingRequestId,
    int TurnTimeoutSeconds);

public sealed record OpenMobileConversationCommand(
    Guid UserId,
    Guid CustomerId,
    Guid StoreId,
    string Bearer) : ICommand<MobileConversationResponse>;
