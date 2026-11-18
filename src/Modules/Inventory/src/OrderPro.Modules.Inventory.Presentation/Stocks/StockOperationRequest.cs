namespace OrderPro.Modules.Inventory.Presentation.Stocks;

internal sealed class StockOperationRequest
{
    public Guid ProductId { get; init; }
    public Guid WarehouseId { get; init; }
    public decimal Quantity { get; init; }
    public string IdempotencyKey { get; init; } = string.Empty;
    public Guid CorrelationId { get; init; }
    public string RowVersion { get; init; } = string.Empty;
}
