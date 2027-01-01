using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.SalesAi.Application.Decisions.Queries.ListDecisions;

public interface IListDecisionsQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<ListedDecision>> ReadAsync(ListDecisionsQuery request, CancellationToken cancellationToken);
}
