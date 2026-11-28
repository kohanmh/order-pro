using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.DeliverySlots;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class RoutingTests
{
    [Fact]
    public void SlotNeverOverbooksAndCannotShrinkBelowReservations()
    {
        DeliverySlot slot = OrderingFactory.Value(DeliverySlot.Create(
            Guid.NewGuid(),
            new DateOnly(2026, 8, 20),
            new TimeOnly(9, 0),
            new TimeOnly(11, 0),
            2));

        Assert.True(slot.Reserve().IsSuccess);
        Assert.True(slot.Reserve().IsSuccess);

        Result overbooked = slot.Reserve();
        Result shrink = slot.UpdateCapacity(1);

        Assert.True(overbooked.IsFailure);
        Assert.Equal(RoutingErrors.SlotFull.Code, overbooked.Error.Code);
        Assert.True(shrink.IsFailure);
        Assert.Equal(RoutingErrors.CapacityBelowReserved.Code, shrink.Error.Code);
    }

    [Fact]
    public void RouteRequiresTerminalStopsBeforeCompletion()
    {
        DateTime now = DateTime.UtcNow;
        DeliveryRoute route = OrderingFactory.Value(DeliveryRoute.Create(
            "RT-1",
            Guid.NewGuid(),
            new DateOnly(2026, 8, 20),
            Guid.NewGuid(),
            "VAN",
            now));

        Assert.True(route.Dispatch(now).IsSuccess);

        Result pendingStops = route.Complete(now, false);
        Assert.True(pendingStops.IsFailure);
        Assert.Equal(RoutingErrors.RouteHasPendingStops.Code, pendingStops.Error.Code);

        Assert.True(route.Complete(now, true).IsSuccess);
        Assert.Equal(DeliveryRouteStatus.Completed, route.Status);
    }

    [Fact]
    public void StopRequiresProofAndValidCoordinates()
    {
        DateTime now = DateTime.UtcNow;
        RouteStop stop = OrderingFactory.Value(RouteStop.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            "address",
            "recipient",
            "phone"));

        Result missingProof = stop.Deliver(null, null, null, null, now);
        Result invalidLatitude = stop.Deliver("proof_of_delivery/signatures/key.webp", null, 91, null, now);

        Assert.True(missingProof.IsFailure);
        Assert.Equal(RoutingErrors.RecipientAndProofRequired.Code, missingProof.Error.Code);
        Assert.True(invalidLatitude.IsFailure);
        Assert.Equal(RoutingErrors.InvalidCoordinates.Code, invalidLatitude.Error.Code);

        Assert.True(stop.Deliver(
            "proof_of_delivery/signatures/key.webp",
            null,
            35.7m,
            51.4m,
            now).IsSuccess);
        Assert.Equal(RouteStopStatus.Delivered, stop.Status);
    }
}
