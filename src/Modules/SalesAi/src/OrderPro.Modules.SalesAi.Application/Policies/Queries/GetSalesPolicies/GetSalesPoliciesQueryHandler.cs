using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Policies;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Policies.Queries.GetSalesPolicies;

internal sealed class GetSalesPoliciesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetSalesPoliciesQuery, PaginatedResult<SalesPolicyItemResponse>>
{
    public async Task<Result<PaginatedResult<SalesPolicyItemResponse>>> Handle(
        GetSalesPoliciesQuery request,
        CancellationToken cancellationToken)
    {
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize switch
        {
            < 1 => 10,
            > 100 => 100,
            _ => request.PageSize
        };
        string term = (request.SearchTerm ?? string.Empty).Trim();
        if (term.Length > 100)
        {
            term = term[..100];
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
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
        int totalCount = await connection.ExecuteScalarAsync<int>($"SELECT COUNT(*) {fromSql};", filter);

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

        List<PolicyRow> rows = (await connection.QueryAsync<PolicyRow>(
            dataSql,
            new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize })).AsList();

        List<SalesPolicyItemResponse> items =
        [
            .. rows.Select(static row =>
            {
                SalesPolicyRules rules = SalesPolicyRulesParser.Parse(row.RuleJson);
                return new SalesPolicyItemResponse(
                    row.Id,
                    row.Name,
                    row.RuleJson,
                    row.IsActive,
                    rules.MaxDiscountPercent ?? row.MaxDiscountPercent,
                    rules.MaxOffersPerDay ?? row.MaxOffersPerDay,
                    row.AllowCreditOffer);
            })
        ];

        return new PaginatedResult<SalesPolicyItemResponse>(items, page, pageSize, totalCount);
    }

    private sealed record PolicyRow(
        Guid Id,
        string Name,
        string RuleJson,
        bool IsActive,
        decimal MaxDiscountPercent,
        int MaxOffersPerDay,
        bool AllowCreditOffer);
}
