namespace OrderPro.Modules.SalesAi.Application.Policies.Queries.GetSalesPolicy;

public interface IGetSalesPolicyQueryRepository
{
    Task<SalesPolicyResponse?> ReadAsync(GetSalesPolicyQuery request, CancellationToken cancellationToken);
}
