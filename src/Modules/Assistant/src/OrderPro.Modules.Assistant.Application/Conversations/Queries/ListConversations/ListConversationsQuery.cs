using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Assistant.Application.Conversations.Queries.ListConversations;

public sealed record AssistantPartyRef(Guid Id, string Name);

public sealed record ListedConversation(
    Guid Id,
    string Title,
    AssistantPartyRef Customer,
    AssistantPartyRef User,
    AssistantPartyRef Store,
    string Status,
    DateTime UpdatedAtUtc);

public sealed record ListConversationsQuery(
    int Page,
    int PageSize,
    string? Status,
    string SearchTerm = "") : IQuery<PaginatedResult<ListedConversation>>;
