
using OrderPro.Modules.Ordering.Domain.OrderExceptions;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.OrderLines;
using OrderPro.Modules.Ordering.Domain.RouteSettlements;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.Modules.Ordering.Domain.Shipments.ShipmentAllocations;
using OrderPro.Modules.Ordering.Domain.Shipments.ShipmentItems;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class StrictFulfillmentWorkflowMigrationTests
{
    private static readonly DateTime Now = new(2026, 8, 23, 6, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ShipmentConsumesInventoryAndCompletesOrder()
    {
        Order order = QuotedOrder(5, 1_000);
        OrderLine line = Assert.Single(order.Lines);
        Shipment shipment = Shipment.Create("SHP-1", order.Id, null, Guid.NewGuid(), "WH", Guid.NewGuid(), Now).Value;
        ShipmentItem item = ShipmentItem.Create(shipment.Id, line.Id, null, 5).Value;
        ShipmentAllocation allocation = ShipmentAllocation.Create(item.Id, Guid.NewGuid(), 5, "LOT-1", null, 100).Value;

        Assert.True(shipment.Ship(Now).IsSuccess);
        allocation.Commit(Now);
        allocation.Commit(Now.AddMinutes(1));
        Assert.True(item.RecordOutcome(5, 0, 0).IsSuccess);
        OrderLineSettlementTotals totals = OrderLineSettlementRollup.Calculate(
            line.Quantity,
            [(item.DeliveredQuantity, item.DamagedQuantity)]).Value;
        Assert.True(line.RecordFulfillment(totals.Delivered, totals.Damaged, totals.Backordered).IsSuccess);
        Assert.True(shipment.Deliver(Now.AddMinutes(2), false).IsSuccess);
        Assert.True(OrderLifecycle.EnsureTransition(OrderStatus.Approved, OrderStatus.Shipped).IsSuccess);
        Assert.True(OrderLifecycle.EnsureTransition(OrderStatus.Shipped, OrderStatus.Delivered).IsSuccess);

        Assert.Equal(ShipmentStatus.Delivered, shipment.Status);
        Assert.Equal(5, line.FulfilledQuantity);
        Assert.Equal(0, line.BackorderedQuantity);
        Assert.Equal(0, line.DamagedQuantity);
        Assert.Equal(Now, allocation.CommittedAtUtc);
    }

    [Fact]
    public void PartialDeliveryCreatesExplicitBackorderAndDamage()
    {
        Order order = QuotedOrder(5, 1_000);
        OrderLine line = Assert.Single(order.Lines);
        Shipment shipment = Shipment.Create("SHP-2", order.Id, null, Guid.NewGuid(), "WH", Guid.NewGuid(), Now).Value;
        ShipmentItem item = ShipmentItem.Create(shipment.Id, line.Id, null, 5).Value;

        Assert.True(shipment.Ship(Now).IsSuccess);
        Assert.True(item.RecordOutcome(4, 1, 1).IsSuccess);
        OrderLineSettlementTotals totals = OrderLineSettlementRollup.Calculate(
            line.Quantity,
            [(item.DeliveredQuantity, item.DamagedQuantity)]).Value;
        Assert.True(line.RecordFulfillment(totals.Delivered, totals.Damaged, totals.Backordered).IsSuccess);
        Assert.True(shipment.Deliver(Now.AddMinutes(1), true).IsSuccess);
        OrderException[] exceptions =
        [
            OrderException.Open(line.Id, OrderExceptionType.Shortage, 1, "کسری تحویل", Now).Value,
            OrderException.Open(line.Id, OrderExceptionType.Damage, 1, "آسیب‌دیدگی", Now).Value
        ];

        Assert.Equal(ShipmentStatus.Partial, shipment.Status);
        Assert.Equal(3, line.FulfilledQuantity);
        Assert.Equal(1, line.DamagedQuantity);
        Assert.Equal(1, line.BackorderedQuantity);
        Assert.Equal(2, exceptions.Length);
    }

    [Fact]
    public void DriverCanRecordProofOfDelivery()
    {
        RouteStop stop = RouteStop.Create(Guid.NewGuid(), Guid.NewGuid(), 1, "نشانی ثابت", "", "").Value;
        Assert.True(stop.Deliver(
            null,
            "proof_of_delivery/photos/pod.gif",
            35.700000m,
            51.400000m,
            Now,
            "تحویل‌گیرنده",
            "09120000000").IsSuccess);

        Assert.Equal(RouteStopStatus.Delivered, stop.Status);
        Assert.Equal("تحویل‌گیرنده", stop.RecipientName);
        Assert.Equal("09120000000", stop.RecipientPhone);
        Assert.Equal("proof_of_delivery/photos/pod.gif", stop.ProofPhotoObjectKey);
    }

    private static Order QuotedOrder(int quantity, long unitPrice)
    {
        Order order = Order.Create(Guid.NewGuid(), Guid.NewGuid(), Now, Guid.NewGuid()).Value;
        Assert.True(order.AddQuotedLine(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            quantity,
            unitPrice,
            "IRR",
            Now,
            Now.AddMinutes(-1),
            Now.AddMinutes(1),
            Guid.NewGuid(),
            0,
            "vendor_price",
            "vendor-price:test",
            "Product",
            "SKU",
            "case",
            "Vendor",
            0,
            0,
            0).IsSuccess);
        return order;
    }
}
