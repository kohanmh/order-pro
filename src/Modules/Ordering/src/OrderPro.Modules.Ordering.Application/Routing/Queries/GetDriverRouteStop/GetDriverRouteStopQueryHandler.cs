using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Queries.GetDriverRouteStop;

internal sealed class GetDriverRouteStopQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetDriverRouteStopQuery, RouteStopResponse>
{
    public async Task<Result<RouteStopResponse>> Handle(
        GetDriverRouteStopQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        RouteStopRow? stop = await connection.QuerySingleOrDefaultAsync<RouteStopRow>(new CommandDefinition(
            RoutingQueries.StopSelect +
            """
             INNER JOIN [ordering].DeliveryRoutes AS r ON r.Id = s.RouteId
            WHERE s.Id = @StopId AND r.DriverId = @DriverId
            """,
            new { request.StopId, request.DriverId }, cancellationToken: cancellationToken));
        return stop is null
            ? Result.Failure<RouteStopResponse>(RoutingErrors.StopNotFound(request.StopId))
            : RoutingMaps.Stop(stop);
    }
}
