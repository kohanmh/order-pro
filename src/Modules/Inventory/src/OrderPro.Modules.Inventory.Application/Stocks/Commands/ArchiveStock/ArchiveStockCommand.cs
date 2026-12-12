namespace OrderPro.Modules.Inventory.Application.Stocks.Commands.ArchiveStock;

public sealed record ArchiveStockCommand(Guid StockId) : ICommand;
