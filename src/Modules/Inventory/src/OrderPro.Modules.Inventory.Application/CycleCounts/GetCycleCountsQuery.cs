using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Inventory.Application.CycleCounts;

public sealed record GetCycleCountsQuery(
    int Page,
    int PageSize,
    string? Status,
    Guid? WarehouseId) : IQuery<PaginatedResult<CycleCountResponse>>;
