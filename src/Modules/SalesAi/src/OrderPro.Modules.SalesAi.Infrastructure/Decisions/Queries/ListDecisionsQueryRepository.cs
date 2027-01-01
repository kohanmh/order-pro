using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.SalesAi.Infrastructure.Database.Queries;
using OrderPro.Modules.SalesAi.Application.Decisions.Queries.ListDecisions;

namespace OrderPro.Modules.SalesAi.Infrastructure.Decisions.Queries;

internal sealed class ListDecisionsQueryRepository(IDapperQueryExecutor<SalesAiQueryModule> executor) : IListDecisionsQueryRepository
{
    public async Task<IReadOnlyList<ListedDecision>> ReadAsync(ListDecisionsQuery request, CancellationToken cancellationToken)
    {
        return await executor.QueryAsync<ListedDecision>(QueryConsistency.Eventual, "SalesAi.ListDecisions", "SELECT TOP (200) Id, Kind, CustomerId, ProductId, Outcome, Reason, OccurredAtUtc FROM [salesai].DecisionLogs ORDER BY OccurredAtUtc DESC;", null, cancellationToken);
    }
}
