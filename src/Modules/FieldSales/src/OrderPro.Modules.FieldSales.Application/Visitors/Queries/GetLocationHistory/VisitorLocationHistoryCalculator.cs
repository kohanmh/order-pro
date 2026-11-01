namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetLocationHistory;

internal static class VisitorLocationHistoryCalculator
{
    internal const double StopRadiusMeters = 50;
    internal const int MinimumStopSeconds = 120;

    public static VisitorLocationHistoryResponse Calculate(
        Guid visitorId,
        DateTime fromUtc,
        DateTime toUtc,
        IEnumerable<VisitorTrackPointResponse> source)
    {
        VisitorTrackPointResponse[] points =
        [
            .. source
                .Select(point => point with
                {
                    CapturedAtUtc = EnsureUtc(point.CapturedAtUtc)
                })
                .OrderBy(point => point.CapturedAtUtc)
        ];

        double totalDistanceMeters = 0;
        for (int index = 1; index < points.Length; index++)
        {
            totalDistanceMeters += DistanceMeters(points[index - 1], points[index]);
        }

        VisitorStopResponse[] stops = DetectStops(points);
        long stoppedDurationSeconds = stops.Sum(stop => stop.DurationSeconds);
        long observedDurationSeconds = points.Length < 2
            ? 0
            : Math.Max(0, (long)(points[^1].CapturedAtUtc - points[0].CapturedAtUtc).TotalSeconds);

        return new VisitorLocationHistoryResponse(
            visitorId,
            EnsureUtc(fromUtc),
            EnsureUtc(toUtc),
            points,
            stops,
            totalDistanceMeters,
            Math.Max(0, observedDurationSeconds - stoppedDurationSeconds),
            stoppedDurationSeconds);
    }

    private static VisitorStopResponse[] DetectStops(VisitorTrackPointResponse[] points)
    {
        var stops = new List<VisitorStopResponse>();
        int start = 0;

        while (start < points.Length - 1)
        {
            int end = start + 1;
            while (end < points.Length
                   && DistanceMeters(points[start], points[end]) <= StopRadiusMeters)
            {
                end++;
            }

            int lastInside = end - 1;
            long durationSeconds = Math.Max(
                0,
                (long)(points[lastInside].CapturedAtUtc - points[start].CapturedAtUtc).TotalSeconds);
            if (lastInside > start && durationSeconds >= MinimumStopSeconds)
            {
                VisitorTrackPointResponse[] stopPoints = points[start..(lastInside + 1)];
                stops.Add(new VisitorStopResponse(
                    stopPoints.Average(point => point.Latitude),
                    stopPoints.Average(point => point.Longitude),
                    points[start].CapturedAtUtc,
                    points[lastInside].CapturedAtUtc,
                    durationSeconds,
                    stopPoints.Length));
                start = lastInside + 1;
                continue;
            }

            start++;
        }

        return [.. stops];
    }

    private static double DistanceMeters(
        VisitorTrackPointResponse first,
        VisitorTrackPointResponse second)
    {
        const double earthRadiusMeters = 6_371_000;
        double firstLatitude = DegreesToRadians((double)first.Latitude);
        double secondLatitude = DegreesToRadians((double)second.Latitude);
        double latitudeDelta = secondLatitude - firstLatitude;
        double longitudeDelta = DegreesToRadians((double)(second.Longitude - first.Longitude));
        double halfLatitude = Math.Sin(latitudeDelta / 2);
        double halfLongitude = Math.Sin(longitudeDelta / 2);
        double value = halfLatitude * halfLatitude
            + Math.Cos(firstLatitude) * Math.Cos(secondLatitude) * halfLongitude * halfLongitude;
        return 2 * earthRadiusMeters * Math.Asin(Math.Min(1, Math.Sqrt(value)));
    }

    private static double DegreesToRadians(double degrees) => degrees * Math.PI / 180;

    private static DateTime EnsureUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}
