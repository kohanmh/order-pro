namespace OrderPro.Modules.Inventory.Application.Transfers.Queries.GetStockTransfer;

public sealed record StockTransferLineResponse(
    Guid Id,
    Guid ProductId,
    Guid? LotId,
    decimal Quantity,
    StockTransferNamedRef? Product = null);

public sealed record StockTransferDetailResponse(
    StockTransferResponse Header,
    IReadOnlyList<StockTransferLineResponse> Lines);
