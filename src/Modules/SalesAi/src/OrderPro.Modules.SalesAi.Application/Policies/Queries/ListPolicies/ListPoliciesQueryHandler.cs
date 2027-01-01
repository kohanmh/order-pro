using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.SalesAi.Application.Policies.Queries.ListPolicies;

internal sealed class ListPoliciesQueryHandler(IListPoliciesQueryRepository repository) : IQueryHandler<ListPoliciesQuery, IReadOnlyList<ListedPolicy>>
{
    public async Task<Result<IReadOnlyList<ListedPolicy>>> Handle(ListPoliciesQuery request, CancellationToken cancellationToken) =>
        (await repository.ReadAsync(request, cancellationToken)).ToArray();
}
