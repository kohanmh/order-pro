using OrderPro.Modules.Ordering.Domain.ProductSubstitutions;
using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.Modules.Ordering.Domain.Shipments.ShipmentAllocations;
using OrderPro.Modules.Ordering.Domain.Shipments.ShipmentItems;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class ShipmentTests
{
    [Fact]
    public void ShipmentAllowsPickingOrPackedToShipButRequiresShippingBeforeDelivery()
    {
        DateTime now = DateTime.UtcNow;
        Shipment shipment = CreateShipment("SH-1", now);

        Result beforeShip = shipment.Deliver(now, false);
        Assert.True(beforeShip.IsFailure);
        Assert.Equal(ShipmentErrors.NotShipped.Code, beforeShip.Error.Code);

        Assert.True(shipment.Ship(now).IsSuccess);
        Assert.True(shipment.Deliver(now, false).IsSuccess);
        Assert.Equal(ShipmentStatus.Delivered, shipment.Status);

        Shipment packed = CreateShipment("SH-2", now);
        Assert.True(packed.Pack(now, true, true).IsSuccess);
        Assert.True(packed.Ship(now).IsSuccess);
        Assert.Equal(ShipmentStatus.Shipped, packed.Status);
    }

    [Fact]
    public void ShipmentItemOutcomeMustReconcileToRequestedQuantity()
    {
        ShipmentItem item = OrderingFactory.Value(ShipmentItem.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            10));

        Result incomplete = item.RecordOutcome(8, 1, 0);
        Assert.True(incomplete.IsFailure);
        Assert.Equal(ShipmentErrors.OutcomeInconsistent.Code, incomplete.Error.Code);

        Assert.True(item.RecordOutcome(8, 2, 1).IsSuccess);
        Assert.Equal(2, item.ShortQuantity);
    }

    [Fact]
    public void SubstitutionDecisionIsTerminal()
    {
        DateTime now = DateTime.UtcNow;
        ProductSubstitution substitution = OrderingFactory.Value(ProductSubstitution.Propose(
            Guid.NewGuid(),
            Guid.NewGuid(),
            2,
            100,
            "shortage",
            now));

        Assert.True(substitution.Decide(true, Guid.NewGuid(), now).IsSuccess);
        Assert.Equal(SubstitutionStatus.Accepted, substitution.Status);

        Result secondDecision = substitution.Decide(false, Guid.NewGuid(), now);
        Assert.True(secondDecision.IsFailure);
        Assert.Equal(ShipmentErrors.AlreadyDecided.Code, secondDecision.Error.Code);
    }

    [Fact]
    public void AllocationSnapshotCommitsExactlyOnce()
    {
        ShipmentAllocation allocation = OrderingFactory.Value(ShipmentAllocation.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            2,
            "LOT-1",
            new DateOnly(2027, 1, 1),
            20));
        DateTime first = DateTime.UtcNow;

        allocation.Commit(first);
        allocation.Commit(first.AddHours(1));

        Assert.Equal(first, allocation.CommittedAtUtc);
    }

    private static Shipment CreateShipment(string number, DateTime now) =>
        OrderingFactory.Value(Shipment.Create(
            number,
            Guid.NewGuid(),
            null,
            Guid.NewGuid(),
            "WH",
            Guid.NewGuid(),
            now));
}
