using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Routing;
using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Infrastructure.Routing.Queries;

internal sealed partial class RoutingQueryRepository
{
    internal const string RouteSelect =
        """
        SELECT
            r.Id,
            r.RouteNumber,
            r.VendorBranchId,
            r.ServiceDate,
            r.DriverId,
            r.VehicleNumber,
            r.Status,
            r.DispatchedAtUtc,
            r.CompletedAtUtc,
            r.RowVersion
        FROM [ordering].DeliveryRoutes AS r
        """;

    internal const string StopSelect =
        """
        SELECT
            s.Id,
            s.RouteId,
            s.OrderId,
            s.Sequence,
            s.Status,
            s.DeliveryAddressSnapshot,
            s.RecipientName,
            s.RecipientPhone,
            s.ProofSignatureObjectKey,
            s.ProofPhotoObjectKey,
            s.Latitude,
            s.Longitude,
            s.FailureReason,
            s.RowVersion
        FROM [ordering].RouteStops AS s
        """;

    public async Task<IReadOnlyList<DeliveryRouteResponse>> LoadRoutesAsync(

        DateOnly? serviceDate,
        Guid? driverId,
        string? status,
        CancellationToken cancellationToken)
    {
        string sql = RouteSelect + " WHERE 1 = 1";
        if (serviceDate.HasValue)
        {
            sql += " AND r.ServiceDate = @ServiceDate";
        }

        if (driverId.HasValue)
        {
            sql += " AND r.DriverId = @DriverId";
        }

        bool filterStatus = Enum.TryParse(status, true, out DeliveryRouteStatus parsed);
        if (filterStatus)
        {
            sql += " AND r.Status = @Status";
        }

        sql += " ORDER BY r.ServiceDate, r.RouteNumber";
        IReadOnlyList<DeliveryRouteRow> routes = await executor.QueryAsync<DeliveryRouteRow>(QueryConsistency.Strong, "ordering.routing.routes", sql, new
            {
                ServiceDate = serviceDate,
                DriverId = driverId,
                Status = filterStatus ? parsed.ToString() : null
            }, cancellationToken);
        return await AttachStopsAsync( routes, false, cancellationToken);
    }

    private async Task<IReadOnlyList<DeliveryRouteResponse>> AttachStopsAsync(

        IReadOnlyList<DeliveryRouteRow> routes,
        bool replayed,
        CancellationToken cancellationToken)
    {
        if (routes.Count == 0)
        {
            return [];
        }

        Guid[] ids = routes.Select(x => x.Id).ToArray();
        IReadOnlyList<RouteStopRow> stops = await executor.QueryAsync<RouteStopRow>(QueryConsistency.Strong, "ordering.routing.route-stops", StopSelect + " WHERE s.RouteId IN @Ids ORDER BY s.Sequence", new { Ids = ids }, cancellationToken);
        ILookup<Guid, RouteStopRow> byRoute = stops.ToLookup(x => x.RouteId);
        return routes.Select(route => RoutingMaps.Route(route, byRoute[route.Id], replayed)).ToArray();
    }

    public async Task<DeliveryRouteResponse?> LoadRouteAsync(

        Guid id,
        bool replayed,
        CancellationToken cancellationToken)
    {
        DeliveryRouteRow? route = await executor.QuerySingleOrDefaultAsync<DeliveryRouteRow>(QueryConsistency.Strong, "ordering.routing.route-header", RouteSelect + " WHERE r.Id = @Id", new { Id = id }, cancellationToken);
        if (route is null)
        {
            return null;
        }

        IReadOnlyList<RouteStopRow> stops = await executor.QueryAsync<RouteStopRow>(QueryConsistency.Strong, "ordering.routing.route-stops", StopSelect + " WHERE s.RouteId = @Id ORDER BY s.Sequence", new { Id = id }, cancellationToken);
        return RoutingMaps.Route(route, stops, replayed);
    }
    public Task<RouteStopRow?> LoadDriverStopAsync(Guid stopId, Guid driverId, CancellationToken cancellationToken) =>
        executor.QuerySingleOrDefaultAsync<RouteStopRow>(QueryConsistency.Strong, "ordering.routing.driver-stop",
            StopSelect +
            """
             INNER JOIN [ordering].DeliveryRoutes AS r ON r.Id = s.RouteId
            WHERE s.Id = @StopId AND r.DriverId = @DriverId
            """,
            new { StopId = stopId, DriverId = driverId }, cancellationToken);
}
