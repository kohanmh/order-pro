using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Assistant.Application.Assistant;

namespace OrderPro.Modules.Assistant.Application.Turns.Queries.ListTurns;

public sealed record ListedTurn(
    Guid Id,
    Guid ConversationId,
    string Status,
    string RequestId,
    DateTime CreatedAtUtc,
    string? ErrorCode);

public sealed record ListTurnsQuery(
    int Page,
    int PageSize,
    Guid? ConversationId,
    string? Status) : IQuery<PaginatedAssistantResult<ListedTurn>>;
