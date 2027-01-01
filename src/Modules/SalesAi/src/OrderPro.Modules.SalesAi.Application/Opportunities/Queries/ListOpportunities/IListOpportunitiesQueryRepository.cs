using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.SalesAi.Application.Opportunities.Queries.ListOpportunities;

public interface IListOpportunitiesQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<ListedOpportunity>> ReadAsync(ListOpportunitiesQuery request, CancellationToken cancellationToken);
}
