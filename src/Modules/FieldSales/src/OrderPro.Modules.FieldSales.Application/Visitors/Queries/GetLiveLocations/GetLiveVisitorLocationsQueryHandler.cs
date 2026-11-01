using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetLiveLocations;

internal sealed class GetLiveVisitorLocationsQueryHandler(
    IDbConnectionFactory connections,
    IDateTimeProvider clock)
    : IQueryHandler<GetLiveVisitorLocationsQuery, IReadOnlyList<LiveVisitorLocationResponse>>
{
    public async Task<Result<IReadOnlyList<LiveVisitorLocationResponse>>> Handle(
        GetLiveVisitorLocationsQuery request,
        CancellationToken cancellationToken)
    {
        int activeWithinMinutes = Math.Clamp(request.ActiveWithinMinutes, 1, 60);
        DateTime onlineAfterUtc = clock.UtcNow.AddMinutes(-activeWithinMinutes);
        await using DbConnection connection = await connections.OpenConnectionAsync();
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
            ORDER BY IsOnline DESC, l.ReceivedAtUtc DESC, v.Code;
            """;

        LiveVisitorLocationResponse[] rows =
        [
            .. await connection.QueryAsync<LiveVisitorLocationResponse>(
                new CommandDefinition(
                    sql,
                    new { OnlineAfterUtc = onlineAfterUtc },
                    cancellationToken: cancellationToken))
        ];
        return rows;
    }
}
