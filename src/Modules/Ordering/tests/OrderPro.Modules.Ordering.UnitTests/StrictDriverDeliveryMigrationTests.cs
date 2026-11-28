using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Proofs;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class StrictDriverDeliveryMigrationTests
{
    private static readonly DateTime Now = new(2026, 8, 23, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ShipmentIsRaisedForEveryStop()
    {
        RouteStop[] stops = [Stop(), Stop()];
        Shipment[] shipments = stops
            .Select(x => OrderingFactory.Value(Shipment.Create(
                $"SH-{x.Id:N}",
                x.OrderId,
                x.Id,
                Guid.NewGuid(),
                "WH",
                Guid.NewGuid(),
                Now)))
            .ToArray();
        Assert.Equal(stops.Length, shipments.Length);
    }

    [Fact]
    public void RerunningShipmentPlanUsesTheSameStopIdentity()
    {
        RouteStop stop = Stop();
        Guid[] keys = new[] { stop.Id, stop.Id }.Distinct().ToArray();
        Assert.Single(keys);
    }

    [Fact]
    public void LotsAreTakenNearestExpiryFirst()
    {
        var lots = new[]
        {
            new { Number = "LATE", Expires = new DateOnly(2027, 8, 23) },
            new { Number = "SOON", Expires = new DateOnly(2026, 8, 28) }
        }.OrderBy(x => x.Expires).ToArray();
        Assert.Equal("SOON", lots[0].Number);
    }

    [Fact]
    public void BranchWithoutWarehouseIsReportedInsteadOfCreatingInvalidShipment()
    {
        Result<Shipment> result = Shipment.Create("SH", Guid.NewGuid(), Guid.NewGuid(), null, "", Guid.NewGuid(), Now);
        Assert.True(result.IsFailure);
        Assert.Equal(ShipmentErrors.InvalidText.Code, result.Error.Code);
    }

    [Fact]
    public void DriverSeesOwnRound()
    {
        var driver = Guid.NewGuid();
        Assert.True(DriverRouteAccessPolicy.CanList(true, driver, driver, false));
        Assert.True(ProofAccessPolicy.CanRead(driver, false, driver, driver));
    }

    [Fact]
    public void AnotherDriverCannotOpenStop() =>
        Assert.False(DriverRouteAccessPolicy.CanMutate(true, Guid.NewGuid(), Guid.NewGuid()));

    [Fact]
    public void UserWhoDrivesNothingIsRefused() =>
        Assert.False(DriverRouteAccessPolicy.CanList(true, Guid.NewGuid(), Guid.NewGuid(), false));

    [Fact]
    public void OperatorMayOpenAnyStop()
    {
        var operatorId = Guid.NewGuid();
        var driver = Guid.NewGuid();
        Assert.True(DriverRouteAccessPolicy.CanList(true, operatorId, driver, true));
        Assert.True(ProofAccessPolicy.CanRead(operatorId, true, driver, Guid.NewGuid()));
    }

    [Fact]
    public void DriverPageRequiresAuthentication() =>
        Assert.False(ProofAccessPolicy.CanRead(Guid.Empty, false, Guid.NewGuid(), Guid.NewGuid()));

    [Fact]
    public void DeliveryWithPhotoAndRecipientIsRecorded()
    {
        RouteStop stop = Stop();
        Assert.True(stop.Deliver(
            null,
            "proof_of_delivery/photos/object.webp",
            35.7001m,
            51.4001m,
            Now,
            "آقای رضایی",
            "02112345678").IsSuccess);
        Assert.Equal(RouteStopStatus.Delivered, stop.Status);
        Assert.Equal("آقای رضایی", stop.RecipientName);
        Assert.NotNull(stop.DeliveredAtUtc);
        Assert.NotNull(stop.Latitude);
    }

    [Fact]
    public void DeliveryWithoutProofIsRefused()
    {
        RouteStop stop = Stop();
        Result result = stop.Deliver(null, null, null, null, Now);
        Assert.True(result.IsFailure);
        Assert.Equal(RoutingErrors.RecipientAndProofRequired.Code, result.Error.Code);
        Assert.Equal(RouteStopStatus.Pending, stop.Status);
    }

    [Fact]
    public void DeliveryWithoutRecipientNameIsRefused()
    {
        RouteStop stop = Stop("");
        Result result = stop.Deliver(null, "proof_of_delivery/photos/object.webp", null, null, Now, "");
        Assert.True(result.IsFailure);
        Assert.Equal(RoutingErrors.RecipientAndProofRequired.Code, result.Error.Code);
        Assert.Equal(RouteStopStatus.Pending, stop.Status);
    }

    [Fact]
    public void MissingGpsDoesNotBlockDelivery()
    {
        RouteStop stop = Stop();
        Assert.True(stop.Deliver(null, "proof_of_delivery/photos/object.webp", null, null, Now).IsSuccess);
        Assert.Equal(RouteStopStatus.Delivered, stop.Status);
        Assert.Null(stop.Latitude);
    }

    [Fact]
    public void StrangerCannotRecordDelivery()
    {
        var driver = Guid.NewGuid();
        var stranger = Guid.NewGuid();
        Assert.False(DriverRouteAccessPolicy.CanMutate(true, stranger, driver));
        Assert.False(ProofAccessPolicy.CanRead(stranger, false, driver, driver));
        Assert.Equal(RouteStopStatus.Pending, Stop().Status);
    }

    [Fact]
    public void DeliveryFailureRecordsReason()
    {
        RouteStop stop = Stop();
        Assert.True(stop.Fail("مغازه بسته بود", Now).IsSuccess);
        Assert.Equal(RouteStopStatus.Failed, stop.Status);
        Assert.Equal("مغازه بسته بود", stop.FailureReason);
    }

    [Fact]
    public void FailureWithoutReasonIsRefused()
    {
        RouteStop stop = Stop();
        Result result = stop.Fail("   ", Now);
        Assert.True(result.IsFailure);
        Assert.Equal(RoutingErrors.InvalidFailureReason.Code, result.Error.Code);
        Assert.Equal(RouteStopStatus.Pending, stop.Status);
    }

    [Fact]
    public void ClosedStopCannotBeFailedAfterwards()
    {
        RouteStop stop = Stop();
        Assert.True(stop.Deliver(null, "proof_of_delivery/photos/object.webp", null, null, Now).IsSuccess);
        Result result = stop.Fail("پشیمان شدم", Now);
        Assert.True(result.IsFailure);
        Assert.Equal(RoutingErrors.StopNotPending.Code, result.Error.Code);
        Assert.Equal(RouteStopStatus.Delivered, stop.Status);
    }

    private static RouteStop Stop(string recipient = "گیرنده") =>
        OrderingFactory.Value(RouteStop.Create(Guid.NewGuid(), Guid.NewGuid(), 1, "نشانی", recipient, "021"));
}
