using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.UnitTests.Stocks;

public sealed class SellableQuantityFormulaTests
{
    [Theory]
    [InlineData(100, 0, 0, 100)]
    [InlineData(100, 20, 0, 80)]
    [InlineData(100, 20, 5, 75)]
    [InlineData(100, 100, 0, 0)]
    [InlineData(0, 0, 0, 0)]
    public void Available_quantity_uses_on_hand_minus_reserved_minus_quarantine(
        decimal onHand,
        decimal reserved,
        decimal quarantined,
        decimal expected)
    {
        Stock stock = Stock.Create(Guid.NewGuid(), Guid.NewGuid(), onHand, quarantined, DateTime.UtcNow).Value;
        if (reserved > 0)
        {
            Assert.True(stock.Reserve(reserved, DateTime.UtcNow).IsSuccess);
        }

        Assert.Equal(expected, stock.AvailableQuantity);
    }
}
