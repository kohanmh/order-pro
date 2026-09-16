using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminRouteStops;

internal sealed class GetAdminRouteStopsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminRouteStopsQuery, IReadOnlyList<AdminRouteStopResponse>>
{
    public async Task<Result<IReadOnlyList<AdminRouteStopResponse>>> Handle(
        GetAdminRouteStopsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT TOP (250)
                s.Id,
                s.RouteId,
                s.OrderId,
                s.Sequence,
                s.Status,
                s.DeliveryAddressSnapshot,
                s.RecipientName,
                s.RecipientPhone
            FROM [ordering].RouteStops AS s
            WHERE (@RouteId IS NULL OR s.RouteId = @RouteId)
            ORDER BY s.Sequence, s.Id;
            """;

        List<AdminRouteStopResponse> rows = (await connection.QueryAsync<AdminRouteStopResponse>(
            sql,
            new { request.RouteId })).AsList();
        return rows;
    }
}
