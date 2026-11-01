using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetLocationHistory;

public sealed record GetVisitorLocationHistoryQuery(
    Guid VisitorId,
    DateTime FromUtc,
    DateTime ToUtc) : IQuery<VisitorLocationHistoryResponse>;

public sealed record VisitorLocationHistoryResponse(
    Guid VisitorId,
    DateTime FromUtc,
    DateTime ToUtc,
    IReadOnlyList<VisitorTrackPointResponse> Points,
    IReadOnlyList<VisitorStopResponse> Stops,
    double TotalDistanceMeters,
    long MovingDurationSeconds,
    long StoppedDurationSeconds);

public sealed record VisitorTrackPointResponse(
    decimal Latitude,
    decimal Longitude,
    decimal? AccuracyMeters,
    decimal? AltitudeMeters,
    decimal? SpeedMetersPerSecond,
    decimal? HeadingDegrees,
    DateTime CapturedAtUtc);

public sealed record VisitorStopResponse(
    decimal Latitude,
    decimal Longitude,
    DateTime StartedAtUtc,
    DateTime EndedAtUtc,
    long DurationSeconds,
    int PointCount);
