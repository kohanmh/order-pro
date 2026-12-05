using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetLocationHistory;

internal sealed class GetVisitorLocationHistoryQueryHandler(IDbConnectionFactory connections)
    : IQueryHandler<GetVisitorLocationHistoryQuery, VisitorLocationHistoryResponse>
{
    public async Task<Result<VisitorLocationHistoryResponse>> Handle(
        GetVisitorLocationHistoryQuery request,
        CancellationToken cancellationToken)
    {
        DateTime fromUtc = EnsureUtc(request.FromUtc);
        DateTime toUtc = EnsureUtc(request.ToUtc);
        if (request.VisitorId == Guid.Empty
            || fromUtc == default
            || toUtc <= fromUtc
            || toUtc - fromUtc > TimeSpan.FromDays(31))
        {
            return Result.Failure<VisitorLocationHistoryResponse>(
                VisitorErrors.InvalidLocationHistoryRange);
        }

        await using DbConnection connection = await connections.OpenConnectionAsync(cancellationToken);
        const string visitorSql =
            "SELECT COUNT(1) FROM [fieldsales].VisitorProfiles WHERE Id = @VisitorId;";
        int visitorExists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            visitorSql,
            new { request.VisitorId },
            cancellationToken: cancellationToken));
        if (visitorExists == 0)
        {
            return Result.Failure<VisitorLocationHistoryResponse>(
                VisitorErrors.NotFound(request.VisitorId));
        }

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
            .. await connection.QueryAsync<VisitorTrackPointResponse>(new CommandDefinition(
                locationSql,
                new { request.VisitorId, FromUtc = fromUtc, ToUtc = toUtc },
                cancellationToken: cancellationToken))
        ];

        return VisitorLocationHistoryCalculator.Calculate(
            request.VisitorId,
            fromUtc,
            toUtc,
            points);
    }

    private static DateTime EnsureUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}
