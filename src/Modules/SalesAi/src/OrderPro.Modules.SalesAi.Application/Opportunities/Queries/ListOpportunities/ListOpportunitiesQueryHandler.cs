using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.SalesAi.Application.Opportunities.Queries.ListOpportunities;

internal sealed class ListOpportunitiesQueryHandler(IListOpportunitiesQueryRepository repository) : IQueryHandler<ListOpportunitiesQuery, IReadOnlyList<ListedOpportunity>>
{
    public async Task<Result<IReadOnlyList<ListedOpportunity>>> Handle(ListOpportunitiesQuery request, CancellationToken cancellationToken) =>
        (await repository.ReadAsync(request, cancellationToken)).ToArray();
}
