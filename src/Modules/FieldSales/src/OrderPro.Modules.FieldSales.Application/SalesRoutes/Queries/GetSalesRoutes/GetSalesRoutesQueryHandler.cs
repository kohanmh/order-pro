using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetSalesRoutes;

internal sealed class GetSalesRoutesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetSalesRoutesQuery, PaginatedResult<SalesRouteListItemResponse>>
{
    public async Task<Result<PaginatedResult<SalesRouteListItemResponse>>> Handle(
        GetSalesRoutesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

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

        var parameters = new
        {
            Search = term,
            request.SalesLineId,
            request.VerificationPolicyId,
            request.IsActive
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(
                $"SELECT COUNT(*) {baseSql};",
                parameters,
                cancellationToken: cancellationToken));

        if (totalCount == 0)
        {
            return new PaginatedResult<SalesRouteListItemResponse>([], page, pageSize, 0);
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

        List<SalesRouteListRow> rows = (await connection.QueryAsync<SalesRouteListRow>(
            new CommandDefinition(
                dataSql,
                new
                {
                    Search = term,
                    request.SalesLineId,
                    request.VerificationPolicyId,
                    request.IsActive,
                    Offset = (page - 1) * pageSize,
                    PageSize = pageSize
                },
                cancellationToken: cancellationToken))).AsList();

        List<SalesRouteListItemResponse> items = [.. rows.Select(Map)];
        return new PaginatedResult<SalesRouteListItemResponse>(items, page, pageSize, totalCount);
    }

    private static SalesRouteListItemResponse Map(SalesRouteListRow row) =>
        new(
            row.Id,
            row.Name,
            row.Code,
            row.IsActive,
            row.CityId,
            row.SalesLineId is Guid salesLineId
                ? new SalesRouteNamedRef(salesLineId, row.SalesLineName ?? string.Empty)
                : null,
            row.VerificationPolicyId is Guid policyId
                ? new SalesRouteNamedRef(policyId, row.VerificationPolicyName ?? string.Empty)
                : null,
            row.CreatedAtUtc,
            Convert.ToBase64String(row.RowVersion ?? []));

    private sealed record SalesRouteListRow(
        Guid Id,
        string Name,
        string Code,
        bool IsActive,
        int? CityId,
        Guid? SalesLineId,
        string? SalesLineName,
        Guid? VerificationPolicyId,
        string? VerificationPolicyName,
        DateTime CreatedAtUtc,
        byte[] RowVersion);
}
