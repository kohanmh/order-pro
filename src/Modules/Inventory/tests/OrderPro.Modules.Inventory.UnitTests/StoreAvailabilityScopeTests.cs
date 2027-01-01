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

    private sealed class FakeCustomerApi(IReadOnlyList<Guid> branches) : ICustomerDirectoryApi
    {
        Task<Result> ICustomerDirectoryApi.EnsureRegisteredCustomerAsync(
            Guid userId,
            string firstName,
            string lastName,
            string mobile,
            string nationalCode,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Failure(
                Error.Problem("Customers.RegistrationUnavailable", "Customer registration is not available.")));

        Task<IReadOnlyList<Guid>> ICustomerDirectoryApi.GetAssignedVendorIdsForStoreAsync(
            Guid storeId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        Task<IReadOnlyDictionary<Guid, string>> ICustomerDirectoryApi.GetStoreNamesAsync(
            IReadOnlyList<Guid> storeIds,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());

        Task<IReadOnlyList<Guid>> ICustomerDirectoryApi.FindNearbyActiveStoreIdsAsync(
            Guid originStoreId,
            double radiusKilometers,
            int maxCandidates,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        Task<Result<IReadOnlyDictionary<Guid, string>>> ICustomerDirectoryApi.LookupCustomerNamesAsync(
            IReadOnlyList<Guid> customerIds, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<IReadOnlyDictionary<Guid, string>>> ICustomerDirectoryApi.LookupStoreNamesAsync(
            IReadOnlyList<Guid> storeIds, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<IReadOnlyList<Guid>>> ICustomerDirectoryApi.LookupStoreVendorBranchIdsAsync(
            Guid storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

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




        public Task<bool> IsVendorAssignedToStoreAsync(
            Guid storeId,
            Guid vendorId,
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
