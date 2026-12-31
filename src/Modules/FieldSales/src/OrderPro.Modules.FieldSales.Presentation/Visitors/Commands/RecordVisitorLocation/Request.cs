namespace OrderPro.Modules.FieldSales.Presentation.Visitors.RecordVisitorLocation;

internal sealed class Request
{
    public decimal Latitude { get; init; }
    public decimal Longitude { get; init; }
    public decimal? AccuracyMeters { get; init; }
    public decimal? AltitudeMeters { get; init; }
    public decimal? SpeedMetersPerSecond { get; init; }
    public decimal? HeadingDegrees { get; init; }
    public DateTime CapturedAtUtc { get; init; }
}
