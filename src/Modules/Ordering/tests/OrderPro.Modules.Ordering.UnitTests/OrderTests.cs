using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.OrderLines;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class OrderTests
{
    private static readonly DateTime PricedAt = new(2026, 8, 18, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void CreateCapturesOrderCreatorAndVisitInHeader()
    {
        var userId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var visitId = Guid.NewGuid();

        Order order = OrderingFactory.Value(Order.Create(
            userId,
            Guid.NewGuid(),
            DateTime.UtcNow,
            Guid.NewGuid(),
            creatorId,
            visitId));

        Assert.Equal(userId, order.UserId);
        Assert.Equal(creatorId, order.CreatedByUserId);
        Assert.Equal(visitId, order.VisitId);
    }

    [Theory]
    [InlineData(OrderStatus.Pending, OrderStatus.Approved)]
    [InlineData(OrderStatus.Approved, OrderStatus.Shipped)]
    [InlineData(OrderStatus.Shipped, OrderStatus.Delivered)]
    public void FulfillmentTransitionsMatchLegacyLifecycle(OrderStatus from, OrderStatus to)
    {
        Result result = OrderLifecycle.EnsureTransition(from, to);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void DeliveredOrderCannotBeCancelled()
    {
        Result result = OrderLifecycle.EnsureTransition(OrderStatus.Delivered, OrderStatus.Cancelled);

        Assert.True(result.IsFailure);
        Assert.Equal(OrderErrors.InvalidTransition.Code, result.Error.Code);
    }

    [Fact]
    public void SubmitWithValidLineComputesTotalAndRaisesEvent()
    {
        DateTime now = DateTime.UtcNow;
        Order order = OrderingFactory.Value(Order.Create(Guid.NewGuid(), Guid.NewGuid(), now));

        Assert.True(order.AddLine(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            3,
            125_000,
            "IRR",
            PricedAt,
            PricedAt.AddHours(-1),
            PricedAt.AddHours(1)).IsSuccess);
        Assert.True(order.Submit().IsSuccess);

        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(375_000, order.TotalMinorUnits);
    }

    [Fact]
    public void AddLineWithDifferentCurrencyIsRejected()
    {
        Order order = OrderingFactory.Value(Order.Create(Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow));
        Assert.True(order.AddLine(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            10,
            "IRR",
            PricedAt,
            PricedAt.AddMinutes(-1),
            null).IsSuccess);

        Result result = order.AddLine(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            10,
            "USD",
            PricedAt,
            PricedAt.AddMinutes(-1),
            null);

        Assert.True(result.IsFailure);
        Assert.Equal(OrderErrors.CurrencyMismatch.Code, result.Error.Code);
    }

    [Fact]
    public void AddLineRejectsExpiredPricingSnapshot()
    {
        Order order = OrderingFactory.Value(Order.Create(Guid.NewGuid(), Guid.NewGuid(), PricedAt));

        Result result = order.AddLine(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            10,
            "IRR",
            PricedAt,
            PricedAt.AddHours(-2),
            PricedAt);

        Assert.True(result.IsFailure);
        Assert.Equal(OrderErrors.PriceSnapshotNotEffective.Code, result.Error.Code);
    }

    [Fact]
    public void PriceSnapshotRemainsOnSubmittedLine()
    {
        Order order = OrderingFactory.Value(Order.Create(Guid.NewGuid(), Guid.NewGuid(), PricedAt));
        var vendorProductId = Guid.NewGuid();
        var priceId = Guid.NewGuid();

        Assert.True(order.AddLine(
            Guid.NewGuid(),
            vendorProductId,
            priceId,
            2,
            42_000,
            "IRR",
            PricedAt,
            PricedAt.AddDays(-1),
            PricedAt.AddDays(1)).IsSuccess);
        Assert.True(order.Submit().IsSuccess);

        OrderLine line = Assert.Single(order.Lines);
        Assert.Equal(vendorProductId, line.VendorProductId);
        Assert.Equal(priceId, line.PriceId);
        Assert.Equal(42_000, line.UnitPriceMinorUnits);
        Assert.Equal(PricedAt, line.PricedAtUtc);
    }

    [Fact]
    public void CatalogBasePriceDoesNotRequireVendorPriceIdentifier()
    {
        Order order = OrderingFactory.Value(Order.Create(Guid.NewGuid(), Guid.NewGuid(), PricedAt));

        Result result = order.AddQuotedLine(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.Empty,
            12,
            1_469_945,
            "IRR",
            PricedAt,
            PricedAt,
            null,
            Guid.NewGuid(),
            0,
            "base_price",
            "catalog-product-base-price",
            "Product",
            "SKU",
            "Piece",
            "Vendor",
            0,
            0,
            0);

        Assert.True(result.IsSuccess);
        OrderLine line = Assert.Single(order.Lines);
        Assert.Equal(Guid.Empty, line.PriceId);
        Assert.Equal("base_price", line.PricingSource);
    }

    [Fact]
    public void NonCatalogPricingStillRequiresPriceIdentifier()
    {
        Order order = OrderingFactory.Value(Order.Create(Guid.NewGuid(), Guid.NewGuid(), PricedAt));

        Result result = order.AddQuotedLine(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.Empty,
            1,
            100,
            "IRR",
            PricedAt,
            PricedAt,
            null,
            Guid.NewGuid(),
            0,
            "vendor_price",
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            0,
            0,
            0);

        Assert.True(result.IsFailure);
        Assert.Equal(OrderErrors.LineIdentifiersRequired.Code, result.Error.Code);
    }

    [Fact]
    public void SubmitWithoutLinesIsRejected()
    {
        Order order = OrderingFactory.Value(Order.Create(Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow));

        Result result = order.Submit();

        Assert.True(result.IsFailure);
        Assert.Equal(OrderErrors.EmptyOrder.Code, result.Error.Code);
    }
}
