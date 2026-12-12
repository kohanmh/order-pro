namespace OrderPro.Modules.Inventory.Application.Stocks.Commands.IssueStock;

public sealed record IssueStockCommand(
    Guid ProductId,
    Guid WarehouseId,
    decimal Quantity,
    string IdempotencyKey,
    Guid CorrelationId,
    string RowVersion) : ICommand<InventoryOperationResponse>;
