using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Application.PurchaseReceipts.Queries.GetPurchaseReceipt;
using OrderPro.Modules.Inventory.Application.PurchaseReceipts.Queries.GetPurchaseReceipts;
using OrderPro.Modules.Pricing.PublicApi;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.Inventory.Application.PurchaseReceipts.Queries;

internal interface IPurchaseReceiptsQueryRepository : IQueryRepository
{
    Task<PurchaseReceiptMapping.ReceiptRow?> GetPurchaseReceiptHeaderAsync(Guid receiptId, CancellationToken cancellationToken);
    Task<List<GetPurchaseReceiptQueryHandler.LineRow>> GetPurchaseReceiptLinesAsync(Guid receiptId, CancellationToken cancellationToken);
    Task<int> GetPurchaseReceiptsCountAsync(string? status, Guid? warehouseId, string? search, int hasBranchMatch, IReadOnlyCollection<Guid> branchIds, CancellationToken cancellationToken);
    Task<List<PurchaseReceiptMapping.ReceiptRow>> GetPurchaseReceiptsRowsAsync(string? status, Guid? warehouseId, string? search, int hasBranchMatch, IReadOnlyCollection<Guid> branchIds, int offset, int pageSize, CancellationToken cancellationToken);
}
