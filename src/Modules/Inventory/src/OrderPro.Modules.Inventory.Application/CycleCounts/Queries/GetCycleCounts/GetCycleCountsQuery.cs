using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Inventory.Application.CycleCounts.Queries.GetCycleCounts;

public sealed record GetCycleCountsQuery(
    int Page,
    int PageSize,
    string? Status,
    Guid? WarehouseId,
    string SearchTerm = "") : IQuery<PaginatedResult<CycleCountResponse>>;
