using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Inventory.Application.PurchaseReceipts.Queries.GetPurchaseReceipts;

public sealed record GetPurchaseReceiptsQuery(
    int Page,
    int PageSize,
    string? Status,
    Guid? WarehouseId,
    string SearchTerm = "") : IQuery<PaginatedResult<PurchaseReceiptResponse>>;
