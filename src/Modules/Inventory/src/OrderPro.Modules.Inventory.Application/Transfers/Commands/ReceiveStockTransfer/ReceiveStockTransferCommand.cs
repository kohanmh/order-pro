namespace OrderPro.Modules.Inventory.Application.Transfers.Commands.ReceiveStockTransfer;

public sealed record ReceiveStockTransferCommand(
    Guid TransferId,
    string RowVersion,
    string IdempotencyKey) : ICommand<StockTransferResponse>;
