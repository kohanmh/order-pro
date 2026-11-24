namespace OrderPro.Modules.Inventory.PublicApi;

public sealed record InventoryBranchProductScope(
    Guid VendorBranchId,
    IReadOnlyList<Guid> ProductIds);

public interface IInventoryApi
{
    Task<IReadOnlyDictionary<Guid, bool>> GetPositiveStockMapAsync(
        Guid storeId,
        IReadOnlyList<InventoryBranchProductScope> branchProducts,
        CancellationToken cancellationToken = default);
}
