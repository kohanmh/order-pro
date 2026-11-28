using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.Visitors;

public sealed class VisitorLocation : Entity
{
    private VisitorLocation()
    {
    }

    private VisitorLocation(
        Guid id,
        Guid visitorId,
        decimal latitude,
        decimal longitude,
        decimal? accuracyMeters,
        decimal? altitudeMeters,
        decimal? speedMetersPerSecond,
        decimal? headingDegrees,
        DateTime capturedAtUtc,
        DateTime receivedAtUtc)
        : base(id)
    {
        VisitorId = visitorId;
        Latitude = latitude;
        Longitude = longitude;
        AccuracyMeters = accuracyMeters;
        AltitudeMeters = altitudeMeters;
        SpeedMetersPerSecond = speedMetersPerSecond;
        HeadingDegrees = headingDegrees;
        CapturedAtUtc = capturedAtUtc;
        ReceivedAtUtc = receivedAtUtc;
    }

    public Guid VisitorId { get; private set; }
    public decimal Latitude { get; private set; }
    public decimal Longitude { get; private set; }
    public decimal? AccuracyMeters { get; private set; }
    public decimal? AltitudeMeters { get; private set; }
    public decimal? SpeedMetersPerSecond { get; private set; }
    public decimal? HeadingDegrees { get; private set; }
    public DateTime CapturedAtUtc { get; private set; }
    public DateTime ReceivedAtUtc { get; private set; }

    public static Result<VisitorLocation> Create(
        Guid visitorId,
        decimal latitude,
        decimal longitude,
        decimal? accuracyMeters,
        decimal? altitudeMeters,
        decimal? speedMetersPerSecond,
        decimal? headingDegrees,
        DateTime capturedAtUtc,
        DateTime receivedAtUtc)
    {
        if (visitorId == Guid.Empty
            || latitude is < -90 or > 90
            || longitude is < -180 or > 180
            || accuracyMeters is < 0 or > 100_000
            || speedMetersPerSecond is < 0 or > 200
            || headingDegrees is < 0 or >= 360
            || capturedAtUtc == default
            || capturedAtUtc > receivedAtUtc.AddMinutes(5)
            || capturedAtUtc < receivedAtUtc.AddDays(-1))
        {
            return Result.Failure<VisitorLocation>(VisitorErrors.InvalidLocation);
        }

        return new VisitorLocation(
            Guid.NewGuid(),
            visitorId,
            latitude,
            longitude,
            accuracyMeters,
            altitudeMeters,
            speedMetersPerSecond,
            headingDegrees,
            capturedAtUtc,
            receivedAtUtc);
    }
}

public interface IVisitorLocationRepository
{
    void Insert(VisitorLocation location);
}
