namespace OrderPro.Modules.Inventory.Domain.Warehouses;

public interface IWarehouseRepository
{
    Task<Warehouse?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Warehouse?> GetFirstActiveAsync(CancellationToken cancellationToken = default);
    Task<Warehouse?> GetActiveByVendorBranchAsync(Guid vendorBranchId, CancellationToken cancellationToken = default);
    Task<bool> IsActiveAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default);
    Task<bool> HasOccupancyAsync(Guid warehouseId, CancellationToken cancellationToken = default);
    void Insert(Warehouse warehouse);
    void Delete(Warehouse warehouse);
}
