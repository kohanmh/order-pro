using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.PublicApi;

public sealed record InventoryBranchProductScope(
    Guid VendorBranchId,
    IReadOnlyList<Guid> ProductIds)
{
    public IReadOnlyDictionary<Guid, int>? MinimumQuantities { get; init; }
}

public interface IInventoryApi
{
    Task<Result<decimal>> GetAvailableQuantityAsync(
        Guid productId,
        Guid storeId,
        Guid? vendorBranchId = null,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    Task<IReadOnlyDictionary<Guid, bool>> GetPositiveStockMapAsync(
        Guid storeId,
        IReadOnlyList<InventoryBranchProductScope> branchProducts,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyDictionary<Guid, decimal>>> GetAvailableQuantitiesAsync(
        Guid storeId,
        Guid branchId,
        IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
}
