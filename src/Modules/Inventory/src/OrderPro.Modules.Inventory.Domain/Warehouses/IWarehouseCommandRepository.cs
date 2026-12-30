namespace OrderPro.Modules.Inventory.Domain.Warehouses;

public interface IWarehouseCommandRepository : IGenericCommandRepository<Warehouse, Guid>
{
    Task<Warehouse?> GetFirstActiveAsync(CancellationToken cancellationToken = default);
    Task<Warehouse?> GetActiveByVendorBranchAsync(Guid vendorBranchId, CancellationToken cancellationToken = default);
    Task<bool> IsActiveAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default);
    Task<bool> HasOccupancyAsync(Guid warehouseId, CancellationToken cancellationToken = default);
}
