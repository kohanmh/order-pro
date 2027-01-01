using OrderPro.Modules.Assistant.Application.Conversations.Queries;
using OrderPro.Modules.Assistant.Application.Turns.Queries;
using OrderPro.Modules.Assistant.Application.Messages.Queries;
using OrderPro.Modules.Assistant.Application.Memories.Queries;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Assistant.Application.Turns.Queries.ListTurns;

internal sealed class ListTurnsQueryHandler(IAgentTurnQueryRepository agentTurnRepository)
    : IQueryHandler<ListTurnsQuery, PaginatedResult<ListedTurn>>
{
    public async Task<Result<PaginatedResult<ListedTurn>>> Handle(
        ListTurnsQuery request,
        CancellationToken cancellationToken)
    {
        TurnStatus? status = Enum.TryParse(request.Status, true, out TurnStatus parsed) ? parsed : null;

        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        (IReadOnlyList<AgentTurn> items, int total) = await agentTurnRepository.SearchTurnsAsync(
            page,
            pageSize,
            request.ConversationId,
            status,
            term.Length == 0 ? null : term,
            cancellationToken);
        return new PaginatedResult<ListedTurn>(
            items.Select(item => new ListedTurn(
                item.Id,
                item.ConversationId,
                item.Status.ToString(),
                item.RequestId,
                item.CreatedAtUtc,
                item.ErrorCode)).ToList(),
            page,
            pageSize,
            total);
    }
}
