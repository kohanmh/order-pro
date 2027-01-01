namespace OrderPro.Modules.SalesAi.Application.Policies.Queries.ListPolicies;

public interface IListPoliciesQueryRepository
{
    Task<IReadOnlyList<ListedPolicy>> ReadAsync(ListPoliciesQuery request, CancellationToken cancellationToken);
}
