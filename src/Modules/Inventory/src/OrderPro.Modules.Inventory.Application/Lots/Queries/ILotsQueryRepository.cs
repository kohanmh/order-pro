using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Application.Lots.Queries.GetLot;
using OrderPro.Modules.Inventory.Application.Lots.Queries.GetLots;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.Inventory.Application.Lots.Queries;

internal interface ILotsQueryRepository : IQueryRepository
{
    Task<InventoryLotMapping.LotRow?> GetLotAsync(Guid lotId, CancellationToken cancellationToken);
    Task<int> GetLotsCountAsync(Guid? warehouseId, Guid? productId, string? status, DateTime? expiresFromUtc, DateTime? expiresToUtc, string? search, int hasProductMatch, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken);
    Task<List<InventoryLotMapping.LotRow>> GetLotsRowsAsync(Guid? warehouseId, Guid? productId, string? status, DateTime? expiresFromUtc, DateTime? expiresToUtc, string? search, int hasProductMatch, IReadOnlyCollection<Guid> productIds, int offset, int pageSize, CancellationToken cancellationToken);
}
