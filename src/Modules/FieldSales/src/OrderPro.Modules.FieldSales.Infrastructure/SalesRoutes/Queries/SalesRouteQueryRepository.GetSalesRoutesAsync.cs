using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetSalesRoutes;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.SalesRoutes.Queries;

internal sealed partial class SalesRouteQueryRepository
{
    public async Task<(int TotalCount, List<SalesRouteListRow> Rows)> GetSalesRoutesAsync(int page, int pageSize, string term, Guid? salesLineId, Guid? verificationPolicyId, bool? isActive, CancellationToken cancellationToken)
    {

        const string baseSql =
            """
            FROM [fieldsales].SalesRoutes AS r
            LEFT JOIN [fieldsales].SalesLines AS line ON line.Id = r.SalesLineId
            LEFT JOIN [fieldsales].VisitVerificationPolicies AS policy ON policy.Id = r.VerificationPolicyId
            WHERE
                (
                    @Search IS NULL
                    OR @Search = ''
                    OR r.Name LIKE N'%' + @Search + N'%'
                    OR r.Code LIKE N'%' + @Search + N'%'
                    OR ISNULL(line.Name, N'') LIKE N'%' + @Search + N'%'
                    OR ISNULL(policy.Name, N'') LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), r.Id) LIKE N'%' + @Search + N'%'
                )
                AND (@SalesLineId IS NULL OR r.SalesLineId = @SalesLineId)
                AND (@VerificationPolicyId IS NULL OR r.VerificationPolicyId = @VerificationPolicyId)
                AND (@IsActive IS NULL OR r.IsActive = @IsActive)
            """;

        var parameters = new { Search = term, SalesLineId = salesLineId, VerificationPolicyId = verificationPolicyId, IsActive = isActive };

        int totalCount = await executor.ExecuteScalarAsync<int>(QueryConsistency.Eventual, "fieldsales.GetSalesRoutes.ExecuteScalarAsync", $"SELECT COUNT(*) {baseSql};",
                parameters,
                cancellationToken);

        if (totalCount == 0)
        {
            return (0, []);
        }

        string dataSql =
            $"""
            SELECT
                r.Id,
                r.Name,
                r.Code,
                r.IsActive,
                r.CityId,
                r.SalesLineId,
                line.Name AS SalesLineName,
                r.VerificationPolicyId,
                policy.Name AS VerificationPolicyName,
                r.CreatedAtUtc,
                r.RowVersion
            {baseSql}
            ORDER BY r.Code
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var rows = (await executor.QueryAsync<SalesRouteListRow>(QueryConsistency.Eventual, "fieldsales.GetSalesRoutes.QueryAsync", dataSql,
                new { parameters.Search, parameters.SalesLineId, parameters.VerificationPolicyId, parameters.IsActive, Offset = (page - 1) * pageSize,
                    PageSize = pageSize
                },
                cancellationToken)).ToList();
        return (totalCount, rows);
    }
}
