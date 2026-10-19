using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetSalesRoutes;

internal sealed class GetSalesRoutesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetSalesRoutesQuery, IReadOnlyList<SalesRouteListItemResponse>>
{
    public async Task<Result<IReadOnlyList<SalesRouteListItemResponse>>> Handle(
        GetSalesRoutesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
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
            FROM [fieldsales].SalesRoutes AS r
            LEFT JOIN [fieldsales].SalesLines AS line ON line.Id = r.SalesLineId
            LEFT JOIN [fieldsales].VisitVerificationPolicies AS policy ON policy.Id = r.VerificationPolicyId
            ORDER BY r.Code;
            """;

        List<SalesRouteListRow> rows = (await connection.QueryAsync<SalesRouteListRow>(sql)).AsList();
        return rows.Select(Map).ToList();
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
