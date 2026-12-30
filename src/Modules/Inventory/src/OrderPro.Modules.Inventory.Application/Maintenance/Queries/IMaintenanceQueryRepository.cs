using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Inventory.Application.Maintenance.Queries.GetInventoryDiscrepancies;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.Inventory.Application.Maintenance.Queries;

internal interface IMaintenanceQueryRepository : IQueryRepository
{
    Task<List<InventoryDiscrepancyResponse>> GetInventoryDiscrepanciesAsync(DateOnly today, CancellationToken cancellationToken);
}
