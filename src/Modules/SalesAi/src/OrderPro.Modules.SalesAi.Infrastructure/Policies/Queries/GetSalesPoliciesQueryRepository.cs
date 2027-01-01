using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.SalesAi.Infrastructure.Database.Queries;
using OrderPro.Modules.SalesAi.Application.Policies.Queries.GetSalesPolicies;

namespace OrderPro.Modules.SalesAi.Infrastructure.Policies.Queries;

internal sealed class GetSalesPoliciesQueryRepository(IDapperQueryExecutor<SalesAiQueryModule> executor) : IGetSalesPoliciesQueryRepository
{
    public async Task<(int TotalCount, List<GetSalesPoliciesRow> Rows)> ReadAsync(int page, int pageSize, string term, CancellationToken cancellationToken)
    {
        const string fromSql =
            """
            FROM [salesai].Policies AS p
            WHERE (
                @Search IS NULL
                OR @Search = ''
                OR LOWER(p.Name) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(p.Code) LIKE '%' + LOWER(@Search) + '%')
            """;

        var filter = new { Search = term };
        int totalCount = await executor.ExecuteScalarAsync<int>(QueryConsistency.Eventual, "SalesAi.GetSalesPolicies.ExecuteScalarAsync", $"SELECT COUNT(*) {fromSql};", filter, cancellationToken);

        const string dataSql =
            $"""
            SELECT
                p.Id,
                p.Name,
                p.RuleJson,
                p.IsActive,
                p.MaxDiscountPercent,
                p.MaxOffersPerDay,
                p.AllowCreditOffer
            {fromSql}
            ORDER BY p.Priority, p.Name, p.Id
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        var rows = (await executor.QueryAsync<GetSalesPoliciesRow>(QueryConsistency.Eventual, "SalesAi.GetSalesPolicies.QueryAsync",
            dataSql,
            new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken)).ToList();
        return (totalCount, rows);
    }
}
