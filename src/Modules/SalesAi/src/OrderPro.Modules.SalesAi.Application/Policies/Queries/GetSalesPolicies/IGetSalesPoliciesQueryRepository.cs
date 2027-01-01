using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.SalesAi.Application.Policies.Queries.GetSalesPolicies;

public interface IGetSalesPoliciesQueryRepository : IQueryRepository
{
    Task<(int TotalCount, List<GetSalesPoliciesRow> Rows)> ReadAsync(int page, int pageSize, string term, CancellationToken cancellationToken);
}
