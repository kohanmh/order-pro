using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Assistant.Application.Messages.Queries.ListMessages;

public sealed record AssistantConversationRef(Guid Id, string Title);

public sealed record ListedMessage(
    Guid Id,
    AssistantConversationRef Conversation,
    string Role,
    string Body,
    string? ToolName,
    DateTime CreatedAtUtc);

public sealed record ListMessagesQuery(
    int Page,
    int PageSize,
    Guid? ConversationId,
    string? Role,
    string? ToolName) : IQuery<PaginatedResult<ListedMessage>>;
