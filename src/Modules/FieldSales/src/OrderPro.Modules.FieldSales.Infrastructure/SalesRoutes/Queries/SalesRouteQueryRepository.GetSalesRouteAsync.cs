using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetSalesRoutes;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetSalesRoute;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.SalesRoutes.Queries;

internal sealed partial class SalesRouteQueryRepository
{
    public async Task<SalesRouteDetailRow?> GetSalesRouteAsync(GetSalesRouteQuery request, CancellationToken cancellationToken)
    {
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

        SalesRouteDetailRow? row = await executor.QuerySingleOrDefaultAsync<SalesRouteDetailRow>(QueryConsistency.Strong, "fieldsales.GetSalesRoute.QuerySingleOrDefaultAsync", sql, new { request.Id }, cancellationToken);
        return row;
    }
}
