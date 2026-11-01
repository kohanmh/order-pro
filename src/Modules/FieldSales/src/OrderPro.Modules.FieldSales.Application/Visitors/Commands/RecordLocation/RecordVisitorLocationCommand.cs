using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Commands.RecordLocation;

public sealed record RecordVisitorLocationCommand(
    Guid SubjectId,
    decimal Latitude,
    decimal Longitude,
    decimal? AccuracyMeters,
    decimal? AltitudeMeters,
    decimal? SpeedMetersPerSecond,
    decimal? HeadingDegrees,
    DateTime CapturedAtUtc) : ICommand;
