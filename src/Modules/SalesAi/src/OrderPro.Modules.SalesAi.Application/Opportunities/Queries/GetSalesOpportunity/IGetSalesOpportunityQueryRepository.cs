namespace OrderPro.Modules.SalesAi.Application.Opportunities.Queries.GetSalesOpportunity;

public interface IGetSalesOpportunityQueryRepository
{
    Task<GetSalesOpportunityRow?> ReadAsync(GetSalesOpportunityQuery request, CancellationToken cancellationToken);
}
