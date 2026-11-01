using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Policies.Queries.ListPolicies;

internal sealed class ListPoliciesQueryHandler(ISalesAiRepository store) : IQueryHandler<ListPoliciesQuery, IReadOnlyList<ListedPolicy>>
{
    public async Task<Result<IReadOnlyList<ListedPolicy>>> Handle(ListPoliciesQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<SalesPolicy> rows = await store.ListPoliciesAsync(cancellationToken);
        return rows
            .Where(item => !request.ActiveOnly || item.IsActive)
            .Select(item => new ListedPolicy(item.Id, item.Name, item.RuleJson, item.IsActive))
            .ToArray();
    }
}
