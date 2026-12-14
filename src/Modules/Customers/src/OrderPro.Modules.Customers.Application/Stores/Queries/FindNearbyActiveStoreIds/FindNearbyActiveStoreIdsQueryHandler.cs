using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.FindNearbyActiveStoreIds;

internal sealed class FindNearbyActiveStoreIdsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<FindNearbyActiveStoreIdsQuery, IReadOnlyList<Guid>>
{
    private const double EarthRadiusKm = 6371.0;

    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        FindNearbyActiveStoreIdsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.OriginStoreId == Guid.Empty
            || request.RadiusKilometers <= 0
            || request.MaxCandidates <= 0)
        {
            return Array.Empty<Guid>();
        }

        int maxCandidates = Math.Clamp(request.MaxCandidates, 1, 500);
        double radiusKm = Math.Clamp(request.RadiusKilometers, 0.1, 50);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string originSql =
            """
            SELECT TOP (1) s.Latitude, s.Longitude
            FROM [customers].Stores AS s
            WHERE s.Id = @OriginStoreId
              AND s.IsActive = 1
              AND s.Latitude IS NOT NULL
              AND s.Longitude IS NOT NULL;
            """;

        OriginRow? origin = await connection.QuerySingleOrDefaultAsync<OriginRow>(
            new CommandDefinition(
                originSql,
                new { request.OriginStoreId },
                cancellationToken: cancellationToken));
        if (origin is null)
        {
            return Array.Empty<Guid>();
        }

        // Rough bounding box in degrees (geography), then precise Haversine filter.
        double latDelta = radiusKm / 111.0;
        double lonScale = Math.Max(0.01, Math.Cos(DegreesToRadians((double)origin.Latitude)));
        double lonDelta = radiusKm / (111.0 * lonScale);
        double minLat = (double)origin.Latitude - latDelta;
        double maxLat = (double)origin.Latitude + latDelta;
        double minLon = (double)origin.Longitude - lonDelta;
        double maxLon = (double)origin.Longitude + lonDelta;

        const string nearbySql =
            """
            SELECT TOP (@MaxCandidates)
                s.Id,
                s.Latitude,
                s.Longitude
            FROM [customers].Stores AS s
            WHERE s.IsActive = 1
              AND s.Id <> @OriginStoreId
              AND s.Latitude IS NOT NULL
              AND s.Longitude IS NOT NULL
              AND s.Latitude BETWEEN @MinLat AND @MaxLat
              AND s.Longitude BETWEEN @MinLon AND @MaxLon;
            """;

        List<CandidateRow> candidates = (await connection.QueryAsync<CandidateRow>(
            new CommandDefinition(
                nearbySql,
                new
                {
                    MaxCandidates = maxCandidates,
                    request.OriginStoreId,
                    MinLat = minLat,
                    MaxLat = maxLat,
                    MinLon = minLon,
                    MaxLon = maxLon
                },
                cancellationToken: cancellationToken))).AsList();

        double originLat = (double)origin.Latitude;
        double originLon = (double)origin.Longitude;
        Guid[] nearby =
        [
            .. candidates
                .Where(row => HaversineKm(originLat, originLon, (double)row.Latitude, (double)row.Longitude) <= radiusKm)
                .OrderBy(row => HaversineKm(originLat, originLon, (double)row.Latitude, (double)row.Longitude))
                .Take(maxCandidates)
                .Select(row => row.Id)
        ];

        return nearby;
    }

    private static double HaversineKm(double lat1, double lon1, double lat2, double lon2)
    {
        double dLat = DegreesToRadians(lat2 - lat1);
        double dLon = DegreesToRadians(lon2 - lon1);
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
            + Math.Cos(DegreesToRadians(lat1)) * Math.Cos(DegreesToRadians(lat2))
            * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        double c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return EarthRadiusKm * c;
    }

    private static double DegreesToRadians(double degrees) => degrees * Math.PI / 180.0;

    private sealed record OriginRow(decimal Latitude, decimal Longitude);

    private sealed record CandidateRow(Guid Id, decimal Latitude, decimal Longitude);
}
