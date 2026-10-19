using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Assistant.Application.Conversations.Queries.GetAssistantChat;

public sealed record AssistantChatMessage(Guid Id, string Role, string Body, DateTime CreatedAtUtc);

public sealed record AssistantChatMemory(
    Guid Id,
    string Category,
    string Value,
    string ValueHash,
    string Status,
    DateTime UpdatedAtUtc);

public sealed record AssistantChatResponse(
    Guid ConversationId,
    Guid CustomerId,
    Guid StoreId,
    string Title,
    bool IsActive,
    string? PendingRequestId,
    IReadOnlyList<AssistantChatMessage> Messages,
    IReadOnlyList<AssistantChatMemory> Memories);

public sealed record GetAssistantChatQuery(
    Guid UserId,
    Guid CustomerId,
    Guid StoreId) : IQuery<AssistantChatResponse>;
