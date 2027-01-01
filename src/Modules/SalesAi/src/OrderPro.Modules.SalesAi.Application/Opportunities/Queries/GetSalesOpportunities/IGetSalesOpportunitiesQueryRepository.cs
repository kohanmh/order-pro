using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.SalesAi.Application.Opportunities.Queries.GetSalesOpportunities;

public interface IGetSalesOpportunitiesQueryRepository : IQueryRepository
{
    Task<(int TotalCount, List<GetSalesOpportunitiesRow> Rows)> ReadAsync(int page, int pageSize, string? search, bool hasCustomerMatch, bool hasStoreMatch, bool hasProductMatch, bool hasTypeMatch, Guid[] matchedCustomerIds, Guid[] matchedStoreIds, Guid[] matchedProductIds, string[] matchedTypes, CancellationToken cancellationToken);
}
