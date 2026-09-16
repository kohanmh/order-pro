using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain.Routing;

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
        string? status)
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
        List<DeliveryRouteRow> routes = (await connection.QueryAsync<DeliveryRouteRow>(
            sql,
            new
            {
                ServiceDate = serviceDate,
                DriverId = driverId,
                Status = filterStatus ? parsed.ToString() : null
            })).AsList();
        return await AttachStopsAsync(connection, routes, false);
    }

    public static async Task<IReadOnlyList<DeliveryRouteResponse>> AttachStopsAsync(
        DbConnection connection,
        IReadOnlyList<DeliveryRouteRow> routes,
        bool replayed)
    {
        if (routes.Count == 0)
        {
            return [];
        }

        Guid[] ids = routes.Select(x => x.Id).ToArray();
        List<RouteStopRow> stops = (await connection.QueryAsync<RouteStopRow>(
            StopSelect + " WHERE s.RouteId IN @Ids ORDER BY s.Sequence",
            new { Ids = ids })).AsList();
        ILookup<Guid, RouteStopRow> byRoute = stops.ToLookup(x => x.RouteId);
        return routes.Select(route => RoutingMaps.Route(route, byRoute[route.Id], replayed)).ToArray();
    }

    public static async Task<Result<DeliveryRouteResponse>> LoadRouteAsync(
        DbConnection connection,
        Guid id,
        bool replayed)
    {
        DeliveryRouteRow? route = await connection.QuerySingleOrDefaultAsync<DeliveryRouteRow>(
            RouteSelect + " WHERE r.Id = @Id",
            new { Id = id });
        if (route is null)
        {
            return Result.Failure<DeliveryRouteResponse>(RoutingErrors.RouteNotFound(id));
        }

        List<RouteStopRow> stops = (await connection.QueryAsync<RouteStopRow>(
            StopSelect + " WHERE s.RouteId = @Id ORDER BY s.Sequence",
            new { Id = id })).AsList();
        return RoutingMaps.Route(route, stops, replayed);
    }
}
