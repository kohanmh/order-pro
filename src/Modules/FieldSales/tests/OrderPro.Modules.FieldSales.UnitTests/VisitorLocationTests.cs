using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.UnitTests;

public sealed class VisitorLocationTests
{
    [Fact]
    public void ValidPositionIsRecordedForVisitor()
    {
        var visitorId = Guid.NewGuid();
        DateTime now = DateTime.UtcNow;

        Result<VisitorLocation> result = VisitorLocation.Create(
            visitorId,
            35.7219m,
            51.3347m,
            12.5m,
            1_200m,
            4.2m,
            180m,
            now,
            now);

        Assert.True(result.IsSuccess);
        Assert.Equal(visitorId, result.Value.VisitorId);
        Assert.Equal(now, result.Value.CapturedAtUtc);
    }

    [Theory]
    [InlineData(-91, 51)]
    [InlineData(91, 51)]
    [InlineData(35, -181)]
    [InlineData(35, 181)]
    public void OutOfRangeCoordinatesAreRejected(double latitude, double longitude)
    {
        DateTime now = DateTime.UtcNow;

        Result<VisitorLocation> result = VisitorLocation.Create(
            Guid.NewGuid(),
            (decimal)latitude,
            (decimal)longitude,
            10m,
            null,
            null,
            null,
            now,
            now);

        Assert.True(result.IsFailure);
        Assert.Equal(VisitorErrors.InvalidLocation, result.Error);
    }
}
