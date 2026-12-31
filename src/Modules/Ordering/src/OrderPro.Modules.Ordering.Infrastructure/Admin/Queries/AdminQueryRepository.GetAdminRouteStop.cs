using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminRouteStop;

namespace OrderPro.Modules.Ordering.Infrastructure.Admin.Queries;

internal sealed partial class AdminQueryRepository
{
    public Task<GetAdminRouteStopQueryHandler.StopDetailRow?> GetAdminRouteStopAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                s.Id,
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
                s.DeliveredAtUtc,
                s.RowVersion,
                r.Id AS RouteId,
                r.RouteNumber AS RouteName,
                r.ServiceDate,
                r.DriverId,
                r.VehicleNumber,
                r.Status AS RouteStatus,
                o.Id AS OrderId,
                o.CustomerNameSnapshot AS Customer
            FROM [ordering].RouteStops AS s
            INNER JOIN [ordering].DeliveryRoutes AS r ON r.Id = s.RouteId
            INNER JOIN [ordering].Orders AS o ON o.Id = s.OrderId
            WHERE s.Id = @Id;
            """;
        return executor.QuerySingleOrDefaultAsync<GetAdminRouteStopQueryHandler.StopDetailRow>(QueryConsistency.Strong, "ordering.admin.getadminroutestop", sql, new { Id = id }, cancellationToken);
    }
}
