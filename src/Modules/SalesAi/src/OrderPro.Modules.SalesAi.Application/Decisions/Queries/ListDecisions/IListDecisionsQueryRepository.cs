namespace OrderPro.Modules.SalesAi.Application.Decisions.Queries.ListDecisions;

public interface IListDecisionsQueryRepository
{
    Task<IReadOnlyList<ListedDecision>> ReadAsync(ListDecisionsQuery request, CancellationToken cancellationToken);
}
