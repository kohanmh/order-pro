namespace OrderPro.Modules.SalesAi.Application.Policies.Queries.GetSalesPolicies;

public interface IGetSalesPoliciesQueryRepository
{
    Task<(int TotalCount, List<GetSalesPoliciesRow> Rows)> ReadAsync(int page, int pageSize, string term, CancellationToken cancellationToken);
}
