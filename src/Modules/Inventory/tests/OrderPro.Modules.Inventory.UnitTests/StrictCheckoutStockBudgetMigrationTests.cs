using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.UnitTests;

public sealed class StrictCheckoutStockBudgetMigrationTests
{
    [Fact]
    public void BulkStockMapStillBlocksTheShortLine()
    {
        DateTime now = DateTime.UtcNow;
        Stock[] stocks = [StockRow(100, now), StockRow(1, now), StockRow(100, now)];
        Assert.True(stocks[0].Reserve(2, now).IsSuccess);
        Assert.True(stocks[1].Reserve(2, now).IsFailure);
        Assert.Equal(0, stocks[1].ReservedQuantity);
    }

    [Fact]
    public void BulkStockMapPassesWhenEveryLineIsCovered()
    {
        DateTime now = DateTime.UtcNow;
        Stock[] stocks = Enumerable.Range(0, 6).Select(_ => StockRow(100, now)).ToArray();
        foreach (Stock stock in stocks)
        {
            Assert.True(stock.Reserve(2, now).IsSuccess);
        }

        Assert.All(stocks, x => Assert.Equal(2, x.ReservedQuantity));
    }

    [Fact]
    public void EnforceStockAlwaysPairsWithReservationAndCommit()
    {
        DateTime now = DateTime.UtcNow;
        Stock stock = StockRow(10, now);
        Assert.True(stock.Reserve(4, now).IsSuccess);
        Assert.Equal(6, stock.AvailableQuantity);
        Assert.True(stock.Commit(4, now).IsSuccess);
        Assert.Equal(6, stock.OnHandQuantity);
        Assert.Equal(0, stock.ReservedQuantity);
    }

    private static Stock StockRow(decimal quantity, DateTime now) => InventoryFactory.CreateStock(quantity, now: now);
}
