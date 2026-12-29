using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;

namespace OrderPro.Modules.Inventory.UnitTests;

public sealed class StoreAvailabilityScopeTests
{
    private static readonly Guid BranchA = Guid.NewGuid();
    private static readonly Guid BranchB = Guid.NewGuid();
    private static readonly Guid StoreId = Guid.NewGuid();

    [Fact]
    public async Task Explicit_assigned_branch_scopes_availability_to_that_branch_only()
    {
        var api = new FakeCustomerApi([BranchA, BranchB]);

        Result<IReadOnlyList<Guid>> result = await StoreAvailabilityScope.ResolveVendorBranchIdsAsync(
            api, StoreId, BranchA, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal([BranchA], result.Value);
    }

    [Fact]
    public async Task Explicit_unassigned_branch_never_falls_back_to_all_store_branches()
    {
        var api = new FakeCustomerApi([BranchA, BranchB]);

        Result<IReadOnlyList<Guid>> result = await StoreAvailabilityScope.ResolveVendorBranchIdsAsync(
            api, StoreId, Guid.NewGuid(), TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal("Stocks.BranchUnauthorized", result.Error.Code);
    }

    [Fact]
    public async Task No_explicit_branch_does_not_search_all_store_branches()
    {
        var api = new FakeCustomerApi([BranchA, BranchB]);

        Result<IReadOnlyList<Guid>> result = await StoreAvailabilityScope.ResolveVendorBranchIdsAsync(
            api, StoreId, null, TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
    }

    private sealed class FakeCustomerApi(IReadOnlyList<Guid> branches) : ICustomerApi
    {
        public Task<IReadOnlyList<Guid>> GetStoreVendorBranchIdsAsync(
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(branches);

        public Task<Result<IReadOnlyList<CustomerStoreVendorBranch>>> GetStoreVendorBranchesAsync(
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<CustomerStoreVendorBranch>>(
            [
                .. branches.Select(branch => new CustomerStoreVendorBranch(branch, Guid.NewGuid()))
            ]));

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

        public Task<bool> IsVendorAssignedToStoreAsync(
            Guid storeId,
            Guid vendorId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> IsStoreAccessibleAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CustomerStorefrontAudienceLookup> GetStorefrontAudienceAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Guid>> GetAssignedCustomerCategoryIdsAsync(
            Guid customerId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Guid>> GetAssignedStoreCategoryIdsAsync(
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
            IReadOnlyList<Guid> customerIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerCategoryNamesAsync(
            IReadOnlyList<Guid> customerCategoryIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<Guid, string>> GetStoreCategoryNamesAsync(
            IReadOnlyList<Guid> storeCategoryIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
