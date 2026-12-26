using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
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

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT DISTINCT r.Id, r.Name, r.Code
            FROM [fieldsales].SalesRoutes AS r
            INNER JOIN [fieldsales].RouteVisits AS v ON v.RouteId = r.Id
            WHERE v.VisitorId = @VisitorId AND r.IsActive = 1
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), r.Id) LIKE N'%' + @Search + N'%'
                    OR LOWER(r.Name) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(r.Code) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            ORDER BY r.Code;
            """;

        List<VisitorSalesRouteResponse> rows = (await connection.QueryAsync<VisitorSalesRouteResponse>(new CommandDefinition(
            sql,
            new { VisitorId = visitor.Value.Id, Search = search }, cancellationToken: cancellationToken))).AsList();
        return rows;
    }
}
