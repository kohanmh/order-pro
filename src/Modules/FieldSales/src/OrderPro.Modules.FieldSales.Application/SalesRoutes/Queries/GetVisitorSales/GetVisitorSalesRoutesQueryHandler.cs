using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetVisitorSales;

internal sealed class GetVisitorSalesRoutesQueryHandler(
    IVisitorProfileRepository visitorProfiles,
    IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetVisitorSalesRoutesQuery, IReadOnlyList<VisitorSalesRouteResponse>>
{
    public async Task<Result<IReadOnlyList<VisitorSalesRouteResponse>>> Handle(
        GetVisitorSalesRoutesQuery request,
        CancellationToken cancellationToken)
    {
        Result<VisitorProfile> visitor = await VisitorLookup.GetActiveAsync(
            visitorProfiles,
            request.SubjectId,
            cancellationToken);
        if (visitor.IsFailure)
        {
            return Result.Failure<IReadOnlyList<VisitorSalesRouteResponse>>(visitor.Error);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT DISTINCT r.Id, r.Name, r.Code
            FROM [fieldsales].SalesRoutes AS r
            INNER JOIN [fieldsales].RouteVisits AS v ON v.RouteId = r.Id
            WHERE v.VisitorId = @VisitorId AND r.IsActive = 1
            ORDER BY r.Code;
            """;

        List<VisitorSalesRouteResponse> rows = (await connection.QueryAsync<VisitorSalesRouteResponse>(new CommandDefinition(
            sql,
            new { VisitorId = visitor.Value.Id }, cancellationToken: cancellationToken))).AsList();
        return rows;
    }
}
