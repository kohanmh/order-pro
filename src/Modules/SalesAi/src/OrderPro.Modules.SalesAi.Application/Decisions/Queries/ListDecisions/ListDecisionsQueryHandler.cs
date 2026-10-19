using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Decisions.Queries.ListDecisions;

internal sealed class ListDecisionsQueryHandler(ISalesAiRepository store) : IQueryHandler<ListDecisionsQuery, IReadOnlyList<ListedDecision>>
{
    public async Task<Result<IReadOnlyList<ListedDecision>>> Handle(ListDecisionsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<SalesDecision> rows = await store.ListDecisionsAsync(cancellationToken);
        return rows.Select(item => new ListedDecision(
            item.Id,
            item.Kind.ToString(),
            item.CustomerId,
            item.ProductId,
            item.Outcome.ToString(),
            item.Reason,
            item.OccurredAtUtc)).ToArray();
    }
}
