using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Application.Movements.Queries.GetInventoryOperations;
using OrderPro.Modules.Inventory.Application.Movements.Queries.GetStockMovements;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.Inventory.Application.Movements.Queries;

internal interface IMovementsQueryRepository : IQueryRepository
{
    Task<int> GetInventoryOperationsCountAsync(string? search, CancellationToken cancellationToken);
    Task<List<InventoryOperationItemResponse>> GetInventoryOperationsRowsAsync(string? search, int offset, int pageSize, CancellationToken cancellationToken);
    Task<int> GetStockMovementsCountAsync(Guid? stockId, Guid? productId, Guid? warehouseId, string? movementType, DateTime? fromUtc, DateTime? toUtc, string? search, int hasSearch, int hasProductMatch, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken);
    Task<List<GetStockMovementsQueryHandler.MovementRow>> GetStockMovementsRowsAsync(Guid? stockId, Guid? productId, Guid? warehouseId, string? movementType, DateTime? fromUtc, DateTime? toUtc, string? search, int hasSearch, int hasProductMatch, IReadOnlyCollection<Guid> productIds, int offset, int pageSize, CancellationToken cancellationToken);
}
