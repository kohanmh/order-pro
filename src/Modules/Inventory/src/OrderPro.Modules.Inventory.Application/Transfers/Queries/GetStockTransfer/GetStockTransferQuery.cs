namespace OrderPro.Modules.Inventory.Application.Transfers.Queries.GetStockTransfer;

public sealed record GetStockTransferQuery(Guid TransferId) : IQuery<StockTransferDetailResponse>;
