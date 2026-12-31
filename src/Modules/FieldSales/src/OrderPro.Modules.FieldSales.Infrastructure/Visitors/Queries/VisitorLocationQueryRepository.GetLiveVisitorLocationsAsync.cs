using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetLiveLocations;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.Visitors.Queries;

internal sealed partial class VisitorLocationQueryRepository
{
    public async Task<LiveVisitorLocationResponse[]> GetLiveVisitorLocationsAsync(GetLiveVisitorLocationsQuery request, DateTime onlineAfterUtc, CancellationToken cancellationToken)
    {
        const string sql =
            """
            WITH LatestLocations AS
            (
                SELECT
                    l.VisitorId,
                    l.Latitude,
                    l.Longitude,
                    l.AccuracyMeters,
                    l.SpeedMetersPerSecond,
                    l.HeadingDegrees,
                    l.CapturedAtUtc,
                    l.ReceivedAtUtc,
                    ROW_NUMBER() OVER (PARTITION BY l.VisitorId ORDER BY l.CapturedAtUtc DESC, l.Id DESC) AS Position
                FROM [fieldsales].VisitorLocations AS l
            )
            SELECT
                v.Id AS VisitorId,
                v.UserId,
                v.Code,
                l.Latitude,
                l.Longitude,
                l.AccuracyMeters,
                l.SpeedMetersPerSecond,
                l.HeadingDegrees,
                l.CapturedAtUtc,
                l.ReceivedAtUtc,
                CAST(CASE WHEN l.ReceivedAtUtc >= @OnlineAfterUtc THEN 1 ELSE 0 END AS bit) AS IsOnline
            FROM [fieldsales].VisitorProfiles AS v
            LEFT JOIN LatestLocations AS l ON l.VisitorId = v.Id AND l.Position = 1
            WHERE v.IsActive = 1
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), v.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), v.UserId) LIKE N'%' + @Search + N'%'
                    OR LOWER(v.Code) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            ORDER BY IsOnline DESC, l.ReceivedAtUtc DESC, v.Code;
            """;

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        LiveVisitorLocationResponse[] rows =
        [
            .. await executor.QueryAsync<LiveVisitorLocationResponse>(QueryConsistency.Strong, "fieldsales.GetLiveVisitorLocations.QueryAsync", sql,
                    new { OnlineAfterUtc = onlineAfterUtc, Search = term.Length == 0 ? null : term },
                    cancellationToken)
        ];
        return rows;
    }
}
