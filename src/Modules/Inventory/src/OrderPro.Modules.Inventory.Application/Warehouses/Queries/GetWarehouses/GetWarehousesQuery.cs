using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouses;

public sealed record GetWarehousesQuery(
    int Page,
    int PageSize,
    string SearchTerm = "") : IQuery<PaginatedResult<WarehouseResponse>>;

public sealed record WarehouseResponse(Guid Id, string Name, string Code, bool IsActive);
