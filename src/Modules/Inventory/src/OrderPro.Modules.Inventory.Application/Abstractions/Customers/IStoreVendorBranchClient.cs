using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.Application.Abstractions.Customers;

public interface IStoreVendorBranchClient
{
    Task<Result<IReadOnlyList<Guid>>> GetVendorBranchIdsAsync(
        Guid storeId,
        CancellationToken cancellationToken = default);
}
