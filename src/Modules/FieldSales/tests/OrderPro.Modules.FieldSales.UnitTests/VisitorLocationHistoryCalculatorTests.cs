using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetLocationHistory;

namespace OrderPro.Modules.FieldSales.UnitTests;

public sealed class VisitorLocationHistoryCalculatorTests
{
    private static readonly DateTime FromUtc = new(2026, 11, 1, 5, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void StationaryPointsProduceOneStopWithItsDuration()
    {
        var visitorId = Guid.NewGuid();
        VisitorTrackPointResponse[] points =
        [
            Point(35.700000m, 51.400000m, 0),
            Point(35.700050m, 51.400050m, 60),
            Point(35.700080m, 51.400080m, 180),
            Point(35.705000m, 51.405000m, 240)
        ];

        VisitorLocationHistoryResponse result = VisitorLocationHistoryCalculator.Calculate(
            visitorId,
            FromUtc,
            FromUtc.AddDays(1),
            points);

        VisitorStopResponse stop = Assert.Single(result.Stops);
        Assert.Equal(180, stop.DurationSeconds);
        Assert.Equal(3, stop.PointCount);
        Assert.Equal(180, result.StoppedDurationSeconds);
        Assert.Equal(60, result.MovingDurationSeconds);
        Assert.True(result.TotalDistanceMeters > 500);
        Assert.All(result.Points, point => Assert.Equal(DateTimeKind.Utc, point.CapturedAtUtc.Kind));
    }

    [Fact]
    public void ShortPauseIsNotReportedAsStop()
    {
        VisitorTrackPointResponse[] points =
        [
            Point(35.700000m, 51.400000m, 0),
            Point(35.700010m, 51.400010m, 60),
            Point(35.705000m, 51.405000m, 90)
        ];

        VisitorLocationHistoryResponse result = VisitorLocationHistoryCalculator.Calculate(
            Guid.NewGuid(),
            FromUtc,
            FromUtc.AddDays(1),
            points);

        Assert.Empty(result.Stops);
        Assert.Equal(90, result.MovingDurationSeconds);
        Assert.Equal(0, result.StoppedDurationSeconds);
    }

    private static VisitorTrackPointResponse Point(
        decimal latitude,
        decimal longitude,
        int seconds) =>
        new(latitude, longitude, 5, null, null, null, FromUtc.AddSeconds(seconds));
}
