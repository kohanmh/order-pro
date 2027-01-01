using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Inventory.Domain.Warehouses;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.Infrastructure.Warehouses;

internal sealed class WarehouseRepository(CommandRepositoryContext<InventoryDbContext> session) : GenericCommandRepository<Warehouse, Guid, InventoryDbContext>(session), IWarehouseCommandRepository
{
    public override async Task<Warehouse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<Warehouse>(x => x.Id == id, cancellationToken);

    public Task<Warehouse?> GetFirstActiveAsync(CancellationToken cancellationToken = default) =>
        FirstOrderedWhereAsync(x => x.IsActive, x => x.Code, cancellationToken);

    public Task<Warehouse?> GetActiveByVendorBranchAsync(
        Guid vendorBranchId,
        CancellationToken cancellationToken = default) =>
        FirstOrderedWhereAsync(x => x.IsActive && x.VendorBranchId == vendorBranchId && x.IsDistributorManaged, x => x.Id, cancellationToken);

    public Task<bool> IsActiveAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExistsAsync(x => x.Id == id && x.IsActive, cancellationToken);

    public Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default) =>
        ExistsAsync(
            x => x.Code == code && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public async Task<bool> HasOccupancyAsync(Guid warehouseId, CancellationToken cancellationToken = default)
    {
        if (await ExistsRelatedAsync<Stock>(x => x.WarehouseId == warehouseId, cancellationToken))
        {
            return true;
        }

        if (await ExistsRelatedAsync<InventoryLot>(x => x.WarehouseId == warehouseId, cancellationToken))
        {
            return true;
        }

        return await ExistsRelatedJoinAsync<StockMovement, Stock, Guid>(stock => stock.WarehouseId == warehouseId, movement => movement.StockId, stock => stock.Id, cancellationToken);
    }



}
