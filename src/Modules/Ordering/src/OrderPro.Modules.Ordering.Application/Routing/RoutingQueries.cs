using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Routing;

internal static class RoutingQueries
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

    public static async Task<IReadOnlyList<DeliveryRouteResponse>> LoadRoutesAsync(
        DbConnection connection,
        DateOnly? serviceDate,
        Guid? driverId,
        string? status,
        CancellationToken cancellationToken = default)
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
        List<DeliveryRouteRow> routes = (await connection.QueryAsync<DeliveryRouteRow>(new CommandDefinition(
            sql,
            new
            {
                ServiceDate = serviceDate,
                DriverId = driverId,
                Status = filterStatus ? parsed.ToString() : null
            }, cancellationToken: cancellationToken))).AsList();
        return await AttachStopsAsync(connection, routes, false, cancellationToken);
    }

    public static async Task<IReadOnlyList<DeliveryRouteResponse>> AttachStopsAsync(
        DbConnection connection,
        IReadOnlyList<DeliveryRouteRow> routes,
        bool replayed,
        CancellationToken cancellationToken = default)
    {
        if (routes.Count == 0)
        {
            return [];
        }

        Guid[] ids = routes.Select(x => x.Id).ToArray();
        List<RouteStopRow> stops = (await connection.QueryAsync<RouteStopRow>(new CommandDefinition(
            StopSelect + " WHERE s.RouteId IN @Ids ORDER BY s.Sequence",
            new { Ids = ids }, cancellationToken: cancellationToken))).AsList();
        ILookup<Guid, RouteStopRow> byRoute = stops.ToLookup(x => x.RouteId);
        return routes.Select(route => RoutingMaps.Route(route, byRoute[route.Id], replayed)).ToArray();
    }

    public static async Task<Result<DeliveryRouteResponse>> LoadRouteAsync(
        DbConnection connection,
        Guid id,
        bool replayed,
        CancellationToken cancellationToken = default)
    {
        DeliveryRouteRow? route = await connection.QuerySingleOrDefaultAsync<DeliveryRouteRow>(new CommandDefinition(
            RouteSelect + " WHERE r.Id = @Id",
            new { Id = id }, cancellationToken: cancellationToken));
        if (route is null)
        {
            return Result.Failure<DeliveryRouteResponse>(RoutingErrors.RouteNotFound(id));
        }

        List<RouteStopRow> stops = (await connection.QueryAsync<RouteStopRow>(new CommandDefinition(
            StopSelect + " WHERE s.RouteId = @Id ORDER BY s.Sequence",
            new { Id = id }, cancellationToken: cancellationToken))).AsList();
        return RoutingMaps.Route(route, stops, replayed);
    }
}
