namespace OrderPro.Modules.Customers.Application.Stores.Queries.FindNearbyActiveStoreIds;

internal sealed class FindNearbyActiveStoreIdsQueryHandler(IStoreQueryRepository repository)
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

        StoreOriginCoordinates? origin = await repository.GetStoreCoordinatesAsync(request.OriginStoreId, cancellationToken);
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

        IReadOnlyList<NearbyStoreCandidate> candidates = await repository.FindNearbyStoreCandidatesAsync(request.OriginStoreId, maxCandidates, minLat, maxLat, minLon, maxLon, cancellationToken);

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
}
