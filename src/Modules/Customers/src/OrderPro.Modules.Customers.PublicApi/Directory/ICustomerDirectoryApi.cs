using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.PublicApi;

public interface ICustomerDirectoryApi
{
    Task<Result<IReadOnlyDictionary<Guid, string>>> LookupCustomerNamesAsync(
        IReadOnlyList<Guid> customerIds, CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyDictionary<Guid, string>>> LookupStoreNamesAsync(
        IReadOnlyList<Guid> storeIds, CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<Guid>>> LookupStoreVendorBranchIdsAsync(
        Guid storeId, CancellationToken cancellationToken = default);
}
