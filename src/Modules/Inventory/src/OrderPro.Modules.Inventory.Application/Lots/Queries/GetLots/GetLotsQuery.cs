using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Inventory.Application.Lots.Queries.GetLots;

public sealed record GetLotsQuery(
    int Page,
    int PageSize,
    Guid? WarehouseId,
    Guid? ProductId,
    string? Status,
    string SearchTerm = "",
    DateTime? ExpiresFromUtc = null,
    DateTime? ExpiresToUtc = null) : IQuery<PaginatedResult<InventoryLotResponse>>;
