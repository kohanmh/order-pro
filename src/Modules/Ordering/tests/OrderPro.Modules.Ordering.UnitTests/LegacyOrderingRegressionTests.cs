using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class LegacyOrderingRegressionTests
{
    private static readonly DateTime Now = new(2026, 8, 19, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("../secret.webp")]
    [InlineData("proof_of_delivery/signatures/../secret.webp")]
    [InlineData("proof_of_delivery/photos/wrong-kind.webp")]
    public void DeliveryRejectsEscapingOrWrongKindProofObjects(string signature)
    {
        RouteStop stop = OrderingFactory.Value(RouteStop.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            "تهران",
            "تحویل‌گیرنده",
            "09123456789"));

        Result result = stop.Deliver(signature, null, null, null, Now);

        Assert.True(result.IsFailure);
        Assert.Equal(RouteStopStatus.Pending, stop.Status);
    }

    [Fact]
    public void ValidPrivateProofObjectsAreAcceptedWithoutGps()
    {
        RouteStop stop = OrderingFactory.Value(RouteStop.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            "تهران",
            "تحویل‌گیرنده",
            "09123456789"));

        Assert.True(stop.Deliver(
            "proof_of_delivery/signatures/random.webp",
            "proof_of_delivery/photos/random.webp",
            null,
            null,
            Now).IsSuccess);
        Assert.Equal(RouteStopStatus.Delivered, stop.Status);
    }

    [Fact]
    public void OrderSnapshotsRejectMixedCurrenciesAndExpiredUpperBoundary()
    {
        Order order = OrderingFactory.Value(Order.Create(Guid.NewGuid(), Guid.NewGuid(), Now));
        Assert.True(order.AddLine(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            100,
            "IRR",
            Now,
            Now.AddMinutes(-1),
            Now.AddMinutes(1)).IsSuccess);

        Result mixedCurrency = order.AddLine(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            100,
            "USD",
            Now,
            Now.AddMinutes(-1),
            Now.AddMinutes(1));
        Result expiredSnapshot = order.AddLine(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            100,
            "IRR",
            Now.AddMinutes(1),
            Now,
            Now.AddMinutes(1));

        Assert.True(mixedCurrency.IsFailure);
        Assert.Equal(OrderErrors.CurrencyMismatch.Code, mixedCurrency.Error.Code);
        Assert.True(expiredSnapshot.IsFailure);
        Assert.Equal(OrderErrors.PriceSnapshotNotEffective.Code, expiredSnapshot.Error.Code);
    }
}
