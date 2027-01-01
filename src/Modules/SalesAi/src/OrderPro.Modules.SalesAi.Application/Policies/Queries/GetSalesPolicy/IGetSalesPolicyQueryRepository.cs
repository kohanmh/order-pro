using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.SalesAi.Application.Policies.Queries.GetSalesPolicy;

public interface IGetSalesPolicyQueryRepository : IQueryRepository
{
    Task<SalesPolicyResponse?> ReadAsync(GetSalesPolicyQuery request, CancellationToken cancellationToken);
}
