using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;

namespace OrderPro.Modules.Inventory.Application.Stocks.Commands.CreateStock;

public sealed record CreateStockCommand(
    Guid ProductId,
    Guid WarehouseId,
    decimal OpeningQuantity,
    decimal QuarantinedQuantity,
    string IdempotencyKey,
    Guid CorrelationId) : ICommand<StockAdminResponse>;
