using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Identity;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminRouteStop;

internal sealed class GetAdminRouteStopQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users)
    : IQueryHandler<GetAdminRouteStopQuery, AdminRouteStopDetailResponse>
{
    public async Task<Result<AdminRouteStopDetailResponse>> Handle(
        GetAdminRouteStopQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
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

        StopDetailRow? row = await connection.QuerySingleOrDefaultAsync<StopDetailRow>(new CommandDefinition(
            sql,
            new { request.Id }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<AdminRouteStopDetailResponse>(RoutingErrors.StopNotFound(request.Id));
        }

        IReadOnlyDictionary<Guid, UserDirectoryItem> drivers = await users.GetByIdsAsync(
            [row.DriverId],
            request.AccessToken,
            cancellationToken);
        string driverName = string.Empty;
        if (drivers.TryGetValue(row.DriverId, out UserDirectoryItem? driver))
        {
            driverName = $"{driver.FirstName} {driver.LastName}".Trim();
        }

        return new AdminRouteStopDetailResponse(
            row.Id,
            new AdminRouteStopDetailRoute(
                row.RouteId,
                row.RouteName,
                DateOnly.FromDateTime(row.ServiceDate),
                new AdminRouteStopDriverRef(row.DriverId, driverName),
                row.VehicleNumber,
                OrderingStatusDisplay.DeliveryRoute(row.RouteStatus)),
            new AdminRouteStopOrderRef(row.OrderId, row.Customer),
            row.Sequence,
            OrderingStatusDisplay.RouteStop(row.Status),
            row.DeliveryAddressSnapshot,
            row.RecipientName,
            row.RecipientPhone,
            row.ProofSignatureObjectKey,
            row.ProofPhotoObjectKey,
            row.Latitude,
            row.Longitude,
            row.FailureReason,
            row.DeliveredAtUtc,
            RowVersionParser.ToBase64(row.RowVersion));
    }

    private sealed record StopDetailRow(
        Guid Id,
        int Sequence,
        string Status,
        string DeliveryAddressSnapshot,
        string RecipientName,
        string RecipientPhone,
        string? ProofSignatureObjectKey,
        string? ProofPhotoObjectKey,
        decimal? Latitude,
        decimal? Longitude,
        string FailureReason,
        DateTime? DeliveredAtUtc,
        byte[] RowVersion,
        Guid RouteId,
        string RouteName,
        DateTime ServiceDate,
        Guid DriverId,
        string VehicleNumber,
        string RouteStatus,
        Guid OrderId,
        string Customer);
}
