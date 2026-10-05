using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Abstractions.Inventory;

public interface IInventoryAvailabilityClient
{
    Task<Result<decimal>> GetAvailableAsync(
        Guid productId,
        Guid storeId,
        Guid? vendorBranchId,
        string bearer,
        CancellationToken cancellationToken);
}
