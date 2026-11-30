using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Abstractions.Inventory;

public interface IInventoryAvailabilityClient
{
    async Task<IReadOnlyDictionary<(Guid ProductId, Guid VendorBranchId), decimal>> GetAvailableManyAsync(
        Guid storeId,
        IReadOnlyCollection<(Guid ProductId, Guid VendorBranchId)> products,
        string bearer,
        CancellationToken cancellationToken)
    {
        var available = new Dictionary<(Guid ProductId, Guid VendorBranchId), decimal>();
        foreach ((Guid productId, Guid vendorBranchId) in products.Distinct())
        {
            Result<decimal> result = await GetAvailableAsync(
                productId, storeId, vendorBranchId, bearer, cancellationToken);
            if (result.IsSuccess)
            {
                available[(productId, vendorBranchId)] = result.Value;
            }
        }

        return available;
    }

    Task<Result<decimal>> GetAvailableAsync(
        Guid productId,
        Guid storeId,
        Guid? vendorBranchId,
        string bearer,
        CancellationToken cancellationToken);
}
