using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Assistant.Application.Commands;

public sealed record ListTurnsQuery(
    int Page,
    int PageSize,
    Guid? ConversationId,
    string? Status) : IQuery<PaginatedAssistantResult<ListedTurn>>;
