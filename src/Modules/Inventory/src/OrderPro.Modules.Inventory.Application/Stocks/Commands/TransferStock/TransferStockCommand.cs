namespace OrderPro.Modules.Inventory.Application.Stocks.Commands.TransferStock;

public sealed record TransferStockCommand(
    Guid ProductId,
    Guid SourceWarehouseId,
    Guid DestinationWarehouseId,
    decimal Quantity,
    string IdempotencyKey,
    Guid CorrelationId) : ICommand<InventoryOperationResponse>;
