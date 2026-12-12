namespace OrderPro.Modules.Inventory.Application.Stocks.Commands.AdjustStock;

public sealed record AdjustStockCommand(
    Guid ProductId,
    Guid WarehouseId,
    decimal Quantity,
    string IdempotencyKey,
    Guid CorrelationId,
    string RowVersion) : ICommand<InventoryOperationResponse>;
