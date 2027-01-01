using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.SalesAi.Infrastructure.Database.Queries;
using OrderPro.Modules.SalesAi.Application.Policies.Queries.ListPolicies;

namespace OrderPro.Modules.SalesAi.Infrastructure.Policies.Queries;

internal sealed class ListPoliciesQueryRepository(IDapperQueryExecutor<SalesAiQueryModule> executor) : IListPoliciesQueryRepository
{
    public async Task<IReadOnlyList<ListedPolicy>> ReadAsync(ListPoliciesQuery request, CancellationToken cancellationToken)
    {
        return await executor.QueryAsync<ListedPolicy>(QueryConsistency.Eventual, "SalesAi.ListPolicies", "SELECT Id, Name, RuleJson, IsActive FROM [salesai].Policies WHERE (@ActiveOnly = 0 OR IsActive = 1) ORDER BY Name;", new { request.ActiveOnly }, cancellationToken);
    }
}
