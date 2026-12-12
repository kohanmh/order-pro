namespace OrderPro.Modules.Inventory.Application.Transfers;

public sealed record StockTransferLineRequest(Guid ProductId, Guid? LotId, decimal Quantity);
