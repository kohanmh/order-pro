using OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain.Visitors;

using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetLocationHistory;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries;

namespace OrderPro.Modules.FieldSales.Infrastructure.Visitors.Queries;

internal sealed partial class VisitorLocationQueryRepository
{
    public async Task<VisitorTrackPointResponse[]> GetVisitorLocationHistoryRowsAsync(GetVisitorLocationHistoryQuery request, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken)
    {
        const string locationSql =
            """
            SELECT
                Latitude,
                Longitude,
                AccuracyMeters,
                AltitudeMeters,
                SpeedMetersPerSecond,
                HeadingDegrees,
                CapturedAtUtc
            FROM [fieldsales].VisitorLocations
            WHERE VisitorId = @VisitorId
              AND CapturedAtUtc >= @FromUtc
              AND CapturedAtUtc < @ToUtc
            ORDER BY CapturedAtUtc, Id;
            """;
        VisitorTrackPointResponse[] points =
        [
            .. await executor.QueryAsync<VisitorTrackPointResponse>(QueryConsistency.Strong, "fieldsales.GetVisitorLocationHistoryRows.QueryAsync", locationSql,
                new { request.VisitorId, FromUtc = fromUtc, ToUtc = toUtc },
                cancellationToken)
        ];
        return points;
    }
}
