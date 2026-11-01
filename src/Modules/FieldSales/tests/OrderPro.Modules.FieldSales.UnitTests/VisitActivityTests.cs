using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.UnitTests;

public sealed class VisitActivityTests
{
    [Fact]
    public void CreateStoresSellerAction()
    {
        var visitId = Guid.NewGuid();
        var actorUserId = Guid.NewGuid();
        DateTime occurredAtUtc = new(2026, 11, 1, 8, 30, 0, DateTimeKind.Utc);

        Result<VisitActivity> result = VisitActivity.Create(
            visitId,
            actorUserId,
            VisitActivityActions.VisitStarted,
            null,
            occurredAtUtc);

        Assert.True(result.IsSuccess);
        Assert.Equal(visitId, result.Value.VisitId);
        Assert.Equal(actorUserId, result.Value.ActorUserId);
        Assert.Equal(VisitActivityActions.VisitStarted, result.Value.Action);
        Assert.Equal("{}", result.Value.MetadataJson);
        Assert.Equal(occurredAtUtc, result.Value.OccurredAtUtc);
    }

    [Theory]
    [InlineData("")]
    [InlineData("admin_updated_visit")]
    [InlineData("gps_location_received")]
    public void CreateRejectsNonSellerActivity(string action)
    {
        Result<VisitActivity> result = VisitActivity.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            action,
            null,
            DateTime.UtcNow);

        Assert.True(result.IsFailure);
        Assert.Equal(SalesRouteErrors.InvalidVisitActivity, result.Error);
    }
}
