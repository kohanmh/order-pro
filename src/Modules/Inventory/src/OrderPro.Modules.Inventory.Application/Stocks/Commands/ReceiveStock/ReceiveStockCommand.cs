namespace OrderPro.Modules.Inventory.Application.Stocks.Commands.ReceiveStock;

public sealed record ReceiveStockCommand(
    Guid ProductId,
    Guid WarehouseId,
    decimal Quantity,
    string IdempotencyKey,
    Guid CorrelationId,
    string RowVersion) : ICommand<InventoryOperationResponse>;
