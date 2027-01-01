using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.SalesAi.Infrastructure.Database.Queries;
using OrderPro.Modules.SalesAi.Application.Opportunities.Queries.ListOpportunities;

namespace OrderPro.Modules.SalesAi.Infrastructure.Opportunities.Queries;

internal sealed class ListOpportunitiesQueryRepository(IDapperQueryExecutor<SalesAiQueryModule> executor) : IListOpportunitiesQueryRepository
{
    public async Task<IReadOnlyList<ListedOpportunity>> ReadAsync(ListOpportunitiesQuery request, CancellationToken cancellationToken)
    {
        return await executor.QueryAsync<ListedOpportunity>(QueryConsistency.Strong, "SalesAi.ListOpportunities", "SELECT TOP (200) Id, CustomerId, StoreId, ProductId, Title, OpportunityType, Score, Status, DetectedAtUtc FROM [salesai].Opportunities WHERE (@CustomerId IS NULL OR CustomerId = @CustomerId) AND (@StoreId IS NULL OR StoreId = @StoreId) ORDER BY Score DESC, DetectedAtUtc DESC;", new { CustomerId = request.CustomerId == Guid.Empty ? null : request.CustomerId, StoreId = request.StoreId == Guid.Empty ? null : request.StoreId }, cancellationToken);
    }
}
