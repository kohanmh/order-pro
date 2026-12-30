using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouse;
using OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouses;
using OrderPro.Modules.Inventory.Application.Warehouses.Queries.SearchWarehouses;
using OrderPro.Modules.Inventory.Domain.Warehouses;
using OrderPro.Modules.Pricing.PublicApi;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Queries;

internal interface IWarehousesQueryRepository : IQueryRepository
{
    Task<GetWarehouseQueryHandler.WarehouseDetailRow?> GetWarehouseAsync(Guid warehouseId, CancellationToken cancellationToken);
    Task<int> GetWarehousesCountAsync(string? search, int hasBranchMatch, IReadOnlyCollection<Guid> branchIds, CancellationToken cancellationToken);
    Task<List<GetWarehousesQueryHandler.WarehouseListRow>> GetWarehousesRowsAsync(string? search, int hasBranchMatch, IReadOnlyCollection<Guid> branchIds, int offset, int pageSize, CancellationToken cancellationToken);
    Task<List<SearchWarehousesQueryHandler.WarehouseRow>> SearchWarehousesAsync(string? search, string? cursorName, Guid? cursorId, int take, CancellationToken cancellationToken);
}
