using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetSalesRoutes;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetSalesRoute;

internal sealed class GetSalesRouteQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetSalesRouteQuery, SalesRouteListItemResponse>
{
    public async Task<Result<SalesRouteListItemResponse>> Handle(
        GetSalesRouteQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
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
            WHERE r.Id = @Id;
            """;

        SalesRouteDetailRow? row = await connection.QuerySingleOrDefaultAsync<SalesRouteDetailRow>(
            new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));

        return row is null
            ? Result.Failure<SalesRouteListItemResponse>(SalesRouteErrors.NotFound(request.Id))
            : Map(row);
    }

    private static SalesRouteListItemResponse Map(SalesRouteDetailRow row) =>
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

    private sealed record SalesRouteDetailRow(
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
