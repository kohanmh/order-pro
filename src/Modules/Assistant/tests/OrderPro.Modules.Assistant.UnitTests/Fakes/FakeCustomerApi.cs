using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Assistant.UnitTests.Fakes;

internal sealed class FakeCustomerApi : ICustomerApi
{
    public int AudienceCalls { get; private set; }

    public Task<ImportCustomersResponse> ImportCustomersAsync(
        ImportCustomersRequest request,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<ImportStoresResponse> ImportStoresAsync(
        ImportStoresRequest request,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<ImportStoreVendorBranchesResponse> ImportStoreVendorBranchesAsync(
        ImportStoreVendorBranchesRequest request,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<Guid>> GetStoreVendorBranchIdsAsync(
        Guid storeId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

    public Task<bool> IsVendorAssignedToStoreAsync(
        Guid storeId,
        Guid vendorId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(true);

    public Task<bool> IsStoreAccessibleAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(true);

    public Task<Result<IReadOnlyList<CustomerOrderableBranch>>> GetOrderableBranchesAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        bool delegated = false,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Success<IReadOnlyList<CustomerOrderableBranch>>([]));

    public Task<CustomerStorefrontAudienceLookup> GetStorefrontAudienceAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken = default)
    {
        AudienceCalls++;
        return Task.FromResult(new CustomerStorefrontAudienceLookup(
            CustomerStorefrontAudienceStatus.Accessible,
            new CustomerStorefrontAudience(customerId, storeId, [], [])));
    }

    public Task<IReadOnlyList<Guid>> GetAssignedCustomerCategoryIdsAsync(
        Guid customerId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

    public Task<IReadOnlyList<Guid>> GetAssignedStoreCategoryIdsAsync(
        Guid storeId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

    public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
        IReadOnlyList<Guid> customerIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());

    public Task<IReadOnlyDictionary<Guid, string>> GetCustomerCategoryNamesAsync(
        IReadOnlyList<Guid> customerCategoryIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());

    public Task<IReadOnlyDictionary<Guid, string>> GetStoreCategoryNamesAsync(
        IReadOnlyList<Guid> storeCategoryIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
}
