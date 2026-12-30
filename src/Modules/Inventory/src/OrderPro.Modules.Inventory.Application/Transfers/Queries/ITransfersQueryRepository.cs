using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Application.Transfers.Queries.GetStockTransfer;
using OrderPro.Modules.Inventory.Application.Transfers.Queries.GetStockTransfers;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.Inventory.Application.Transfers.Queries;

internal interface ITransfersQueryRepository : IQueryRepository
{
    Task<StockTransferMapping.TransferRow?> GetStockTransferHeaderAsync(Guid transferId, CancellationToken cancellationToken);
    Task<List<GetStockTransferQueryHandler.TransferLineRow>> GetStockTransferLinesAsync(Guid transferId, CancellationToken cancellationToken);
    Task<int> GetStockTransfersCountAsync(string? status, Guid? warehouseId, string? search, CancellationToken cancellationToken);
    Task<List<StockTransferMapping.TransferRow>> GetStockTransfersRowsAsync(string? status, Guid? warehouseId, string? search, int offset, int pageSize, CancellationToken cancellationToken);
}
