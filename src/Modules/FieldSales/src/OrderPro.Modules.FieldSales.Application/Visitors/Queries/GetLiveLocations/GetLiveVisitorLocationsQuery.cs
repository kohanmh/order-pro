using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetLiveLocations;

public sealed record GetLiveVisitorLocationsQuery(int ActiveWithinMinutes = 2, string SearchTerm = "")
    : IQuery<IReadOnlyList<LiveVisitorLocationResponse>>;

public sealed record LiveVisitorLocationResponse(
    Guid VisitorId,
    Guid UserId,
    string Code,
    decimal? Latitude,
    decimal? Longitude,
    decimal? AccuracyMeters,
    decimal? SpeedMetersPerSecond,
    decimal? HeadingDegrees,
    DateTime? CapturedAtUtc,
    DateTime? ReceivedAtUtc,
    bool IsOnline);
