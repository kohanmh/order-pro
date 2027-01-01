using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.SalesAi.Application.Policies.Queries.ListPolicies;

public interface IListPoliciesQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<ListedPolicy>> ReadAsync(ListPoliciesQuery request, CancellationToken cancellationToken);
}
