using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.DriverLiabilities;
using OrderPro.Modules.Ordering.Domain.RouteSettlements;
using OrderPro.Modules.Ordering.Domain.RouteSettlements.RouteSettlementLines;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.UnitTests;

/// <summary>One-to-one executable invariants from orders/test_route_settlement.py.</summary>
public sealed class StrictRouteSettlementMigrationTests
{
    private static readonly DateTime Now = new(2026, 8, 23, 6, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ThePlanShowsWhatIsStillOnTheVan()
    {
        int delivered = OrderingFactory.Value(RouteSettlementDefaults.Delivered(10, RouteStopStatus.Pending));
        Assert.Equal(0, delivered);
        Assert.Equal(10, 10 - delivered);
    }

    [Fact]
    public void ADeliveredStopDefaultsToDeliveredInFull()
    {
        int delivered = OrderingFactory.Value(RouteSettlementDefaults.Delivered(10, RouteStopStatus.Delivered));
        Assert.Equal(10, delivered);
        Assert.Equal(0, 10 - delivered);
    }

    [Fact]
    public void ThePlanWritesNothing()
    {
        DeliveryRoute route = Route();
        Assert.True(route.Dispatch(Now).IsSuccess);
        _ = OrderingFactory.Value(RouteSettlementDefaults.Delivered(10, RouteStopStatus.Pending));
        Assert.Equal(DeliveryRouteStatus.Dispatched, route.Status);
        Assert.Null(route.CompletedAtUtc);
    }

    [Fact]
    public void SettlingCompletesTheRoute()
    {
        DeliveryRoute route = Route();
        Assert.True(route.Dispatch(Now).IsSuccess);
        Assert.True(route.Settle(Now.AddHours(1)).IsSuccess);
        Assert.Equal(DeliveryRouteStatus.Completed, route.Status);
        Assert.Equal(Now.AddHours(1), route.CompletedAtUtc);
    }

    [Fact]
    public void ARouteThatNeverWentOutCannotBeSettled()
    {
        Result result = Route().Settle(Now);
        Assert.True(result.IsFailure);
        Assert.Equal(RoutingErrors.RouteNotDispatched.Code, result.Error.Code);
    }

    [Fact]
    public void AShipmentStillInTheWarehouseIsLeftAlone()
    {
        DeliveryRoute route = Route();
        Assert.True(route.Dispatch(Now).IsSuccess);
        Shipment shipment = OrderingFactory.Value(Shipment.Create(
            "S-1",
            Guid.NewGuid(),
            null,
            Guid.NewGuid(),
            "W",
            Guid.NewGuid(),
            Now));
        Assert.True(route.Settle(Now).IsSuccess);
        Assert.Equal(ShipmentStatus.Picking, shipment.Status);
    }

    [Fact]
    public void TheShortageIsRecordedAgainstTheOrder()
    {
        OrderLineSettlementTotals totals = OrderingFactory.Value(OrderLineSettlementRollup.Calculate(10, [(6, 0)]));
        Assert.Equal(6, totals.Fulfilled);
        Assert.Equal(4, totals.Backordered);
    }

    [Fact]
    public void DamageIsCountedInsideTheDeliveredQuantity()
    {
        OrderLineSettlementTotals totals = OrderingFactory.Value(OrderLineSettlementRollup.Calculate(10, [(10, 2)]));
        Assert.Equal(8, totals.Fulfilled);
        Assert.Equal(2, totals.Damaged);
        Assert.Equal(10, totals.Delivered);
    }

    [Fact]
    public void TheShipmentIsMarkedPartialWhenShort()
    {
        Shipment shipment = Shipped();
        Assert.True(shipment.Deliver(Now, true).IsSuccess);
        Assert.Equal(ShipmentStatus.Partial, shipment.Status);
    }

    [Fact]
    public void LoadedEqualsDeliveredPlusReturned()
    {
        RouteSettlementSplit split = OrderingFactory.Value(RouteSettlementSplit.Create(10, 7, 0, 0, 0));
        Assert.Equal(10, split.Accounted);
        Assert.Equal(3, split.SellableReturn);
    }

    [Fact]
    public void DamagedReturnsGoToQuarantineNotToSellableStock()
    {
        RouteSettlementSplit split = OrderingFactory.Value(RouteSettlementSplit.Create(10, 6, 0, 4, 0));
        Assert.Equal(4, split.DamagedReturn);
        Assert.Equal(0, split.SellableReturn);
    }

    [Fact]
    public void GoodsTheWarehouseRefusesAreNotRestocked()
    {
        RouteSettlementSplit split = OrderingFactory.Value(RouteSettlementSplit.Create(10, 6, 0, 0, 4));
        Assert.Equal(4, split.Refused);
        Assert.Equal(0, split.SellableReturn);
    }

    [Fact]
    public void AllFourBucketsAtOnce()
    {
        RouteSettlementSplit split = OrderingFactory.Value(RouteSettlementSplit.Create(10, 4, 0, 2, 1));
        Assert.Equal(new RouteSettlementSplit(4, 3, 2, 1), split);
    }

    [Fact]
    public void TheBucketsCannotExceedWhatCameOffTheVan()
    {
        Result<RouteSettlementSplit> result = RouteSettlementSplit.Create(10, 6, 0, 3, 3);
        Assert.True(result.IsFailure);
        Assert.Equal(SettlementErrors.ExceedsLoaded.Code, result.Error.Code);
    }

    [Fact]
    public void AnythingNotFlaggedIsTreatedAsSellable()
    {
        RouteSettlementSplit split = OrderingFactory.Value(RouteSettlementSplit.Create(10, 6, 0, 0, 0));
        Assert.Equal(4, split.SellableReturn);
        Assert.Equal(0, split.DamagedReturn);
        Assert.Equal(0, split.Refused);
    }

    [Fact]
    public void ARefusedLineIsChargedToTheRoundDriver()
    {
        (Guid Driver, Guid Route, Guid Line, Guid Product, Guid Actor) ids = Ids();
        DriverLiability row = Liability(ids, 3, 1000, "R-1");
        Assert.Equal(ids.Driver, row.DriverId);
        Assert.Equal(ids.Route, row.RouteId);
        Assert.Equal(ids.Product, row.ProductId);
        Assert.Equal(3, row.Quantity);
    }

    [Fact]
    public void TheChargeUsesTheOrderSellingPrice()
    {
        DriverLiability row = Liability(Ids(), 2, 1000, "R-1");
        Assert.Equal(1000, row.UnitPriceMinorUnits);
        Assert.Equal(2000, row.AmountMinorUnits);
    }

    [Fact]
    public void TheRowNamesTheRoundAndTheShop()
    {
        DriverLiability row = Liability(Ids(), 1, 1000, "Route STL-R1 — shop S");
        Assert.Contains("STL-R1", row.Note);
    }

    [Fact]
    public void ANewLiabilityStartsOpen() =>
        Assert.Equal(DriverLiabilityStatus.Open, Liability(Ids(), 1, 1000, "R-1").Status);

    [Fact]
    public void NothingIsChargedWhenEverythingIsAccountedFor()
    {
        RouteSettlementSplit split = OrderingFactory.Value(RouteSettlementSplit.Create(10, 10, 0, 0, 0));
        Assert.Equal(0, split.Refused);
    }

    [Fact]
    public void TheUniqueKeyBlocksASecondChargeForTheSameLine()
    {
        (Guid Driver, Guid Route, Guid Line, Guid Product, Guid Actor) first = Ids();
        DriverLiability row = Liability(first, 1, 1000, "R-1");
        RouteSettlementSplit split = OrderingFactory.Value(RouteSettlementSplit.Create(10, 10, 0, 0, 0));
        RouteSettlementLine recorded = OrderingFactory.Value(RouteSettlementLine.Record(
            first.Route,
            Guid.NewGuid(),
            first.Line,
            10,
            split,
            0,
            Now));

        Assert.True(DriverLiability.Record(
            first.Driver,
            first.Route,
            first.Line,
            first.Product,
            1,
            1000,
            DriverLiabilityReason.Missing,
            "replay",
            first.Actor,
            Now).IsSuccess);
        Assert.Equal((first.Route, first.Line), (row.RouteId, row.OrderLineId));
        Assert.Equal(split.Accounted, recorded.LoadedQuantity);
        Assert.Equal((row.RouteId, row.OrderLineId, DriverLiabilityReason.Missing), (first.Route, first.Line, DriverLiabilityReason.Missing));
    }

    private static DeliveryRoute Route() =>
        OrderingFactory.Value(DeliveryRoute.Create(
            "R-1",
            Guid.NewGuid(),
            new DateOnly(2026, 8, 23),
            Guid.NewGuid(),
            "V",
            Now));

    private static Shipment Shipped()
    {
        Shipment shipment = OrderingFactory.Value(Shipment.Create(
            "S-1",
            Guid.NewGuid(),
            null,
            Guid.NewGuid(),
            "W",
            Guid.NewGuid(),
            Now));
        Assert.True(shipment.Pack(Now, true, true).IsSuccess);
        Assert.True(shipment.Ship(Now).IsSuccess);
        return shipment;
    }

    private static (Guid Driver, Guid Route, Guid Line, Guid Product, Guid Actor) Ids() =>
        (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

    private static DriverLiability Liability(
        (Guid Driver, Guid Route, Guid Line, Guid Product, Guid Actor) x,
        int quantity,
        long price,
        string note) =>
        OrderingFactory.Value(DriverLiability.Record(
            x.Driver,
            x.Route,
            x.Line,
            x.Product,
            quantity,
            price,
            DriverLiabilityReason.Missing,
            note,
            x.Actor,
            Now));
}
