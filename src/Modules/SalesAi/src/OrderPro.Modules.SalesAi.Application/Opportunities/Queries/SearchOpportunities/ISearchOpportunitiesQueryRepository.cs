using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.SalesAi.Application.Opportunities.Queries.SearchOpportunities;

public interface ISearchOpportunitiesQueryRepository : IQueryRepository
{
    Task<List<SearchOpportunitiesRow>> ReadAsync(string? search, OpportunitySearchCursor? cursor, int limit, CancellationToken cancellationToken);
}
