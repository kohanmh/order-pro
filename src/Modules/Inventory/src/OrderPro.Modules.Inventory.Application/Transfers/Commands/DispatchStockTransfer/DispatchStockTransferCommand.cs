namespace OrderPro.Modules.Inventory.Application.Transfers.Commands.DispatchStockTransfer;

public sealed record DispatchStockTransferCommand(
    Guid TransferId,
    string RowVersion,
    string IdempotencyKey) : ICommand<StockTransferResponse>;
