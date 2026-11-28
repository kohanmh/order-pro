using OrderPro.Modules.Ordering.Domain.DriverLiabilities;
using OrderPro.Modules.Ordering.Domain.ReturnItems;
using OrderPro.Modules.Ordering.Domain.ReturnRequests;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class ReturnReceivingTests
{
    [Fact]
    public void ReturnItemNeverReceivesBeyondRequested()
    {
        ReturnItem item = OrderingFactory.Value(ReturnItem.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            2,
            ReturnItemCondition.Sellable,
            ReturnResolution.Refund,
            "LOT",
            ""));

        Assert.True(item.Receive(1).IsSuccess);

        Result overflow = item.Receive(2);
        Assert.True(overflow.IsFailure);
        Assert.Equal(ReturnErrors.ReceiptExceedsRequested.Code, overflow.Error.Code);
        Assert.Equal(1, item.ReceivedQuantity);
    }

    [Fact]
    public void DriverLiabilityUsesOriginalSellingPrice()
    {
        DriverLiability liability = OrderingFactory.Value(DriverLiability.Record(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            3,
            120,
            DriverLiabilityReason.Missing,
            "",
            Guid.NewGuid(),
            DateTime.UtcNow));

        Assert.Equal(360, liability.AmountMinorUnits);
    }

    [Fact]
    public void LiabilityResolutionIsAppendPreservingAndTerminal()
    {
        DateTime now = DateTime.UtcNow;
        DriverLiability liability = OrderingFactory.Value(DriverLiability.Record(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            100,
            DriverLiabilityReason.Damaged,
            "",
            Guid.NewGuid(),
            now));

        Assert.True(liability.Resolve(true, Guid.NewGuid(), now).IsSuccess);
        Assert.Equal(DriverLiabilityStatus.Waived, liability.Status);

        Result secondResolve = liability.Resolve(false, Guid.NewGuid(), now);
        Assert.True(secondResolve.IsFailure);
        Assert.Equal(ReturnErrors.AlreadyResolved.Code, secondResolve.Error.Code);
    }
}
