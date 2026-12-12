namespace OrderPro.Modules.Inventory.Application.Transfers;

public sealed record StockTransferNamedRef(Guid Id, string Name);

public sealed record StockTransferResponse(
    Guid Id,
    string TransferNumber,
    Guid SourceWarehouseId,
    Guid DestinationWarehouseId,
    string Status,
    DateTime? DispatchedAtUtc,
    DateTime? ReceivedAtUtc,
    int LineCount,
    string RowVersion,
    bool Replayed,
    StockTransferNamedRef? SourceWarehouse = null,
    StockTransferNamedRef? DestinationWarehouse = null);
