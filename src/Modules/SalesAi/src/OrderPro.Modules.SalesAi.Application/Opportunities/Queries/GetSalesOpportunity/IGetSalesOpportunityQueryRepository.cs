using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.SalesAi.Application.Opportunities.Queries.GetSalesOpportunity;

public interface IGetSalesOpportunityQueryRepository : IQueryRepository
{
    Task<GetSalesOpportunityRow?> ReadAsync(GetSalesOpportunityQuery request, CancellationToken cancellationToken);
}
