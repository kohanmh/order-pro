using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Application.Turns.Queries.ListTurns;

internal sealed class ListTurnsQueryHandler(IAssistantRepository store)
    : IQueryHandler<ListTurnsQuery, PaginatedAssistantResult<ListedTurn>>
{
    public async Task<Result<PaginatedAssistantResult<ListedTurn>>> Handle(
        ListTurnsQuery request,
        CancellationToken cancellationToken)
    {
        TurnStatus? status = Enum.TryParse(request.Status, true, out TurnStatus parsed) ? parsed : null;
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, string.Empty);
        (IReadOnlyList<AgentTurn> items, int total) = await store.SearchTurnsAsync(
            page,
            pageSize,
            request.ConversationId,
            status,
            cancellationToken);
        return new PaginatedAssistantResult<ListedTurn>(
            items.Select(item => new ListedTurn(
                item.Id,
                item.ConversationId,
                item.Status.ToString(),
                item.RequestId,
                item.CreatedAtUtc,
                item.ErrorCode)).ToArray(),
            total,
            page,
            pageSize);
    }
}
