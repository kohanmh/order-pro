using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Inventory.Application.Movements.Queries.GetInventoryOperations;

public sealed record GetInventoryOperationsQuery(int Page, int PageSize)
    : IQuery<PaginatedResult<InventoryOperationItemResponse>>;
