using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Inventory.Application.Transfers.Queries.GetStockTransfers;

public sealed record GetStockTransfersQuery(
    int Page,
    int PageSize,
    string? Status,
    Guid? WarehouseId,
    string SearchTerm = "") : IQuery<PaginatedResult<StockTransferResponse>>;
