namespace OrderPro.Modules.Inventory.Application.Transfers.Commands.CreateStockTransfer;

public sealed record CreateStockTransferCommand(
    Guid ActorUserId,
    string TransferNumber,
    Guid SourceWarehouseId,
    Guid DestinationWarehouseId,
    IReadOnlyList<StockTransferLineRequest> Lines,
    string IdempotencyKey) : ICommand<StockTransferResponse>;
