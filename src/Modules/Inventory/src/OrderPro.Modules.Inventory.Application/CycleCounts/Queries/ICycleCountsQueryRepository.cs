using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Application.CycleCounts.Queries.GetCycleCount;
using OrderPro.Modules.Inventory.Application.CycleCounts.Queries.GetCycleCounts;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.Inventory.Application.CycleCounts.Queries;

internal interface ICycleCountsQueryRepository : IQueryRepository
{
    Task<CycleCountMapping.CountRow?> GetCycleCountHeaderAsync(Guid cycleCountId, CancellationToken cancellationToken);
    Task<List<GetCycleCountQueryHandler.CountLineRow>> GetCycleCountLinesAsync(Guid cycleCountId, CancellationToken cancellationToken);
    Task<int> GetCycleCountsCountAsync(string? status, Guid? warehouseId, string? search, CancellationToken cancellationToken);
    Task<List<CycleCountMapping.CountRow>> GetCycleCountsRowsAsync(string? status, Guid? warehouseId, string? search, int offset, int pageSize, CancellationToken cancellationToken);
}
