using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;

namespace OrderPro.Modules.Inventory.UnitTests.CommerceBaseline;

public sealed class CommerceBaselineAllowedBehaviorTests
{
    [Fact]
    public async Task Explicit_authorized_branch_is_the_only_branch_kept()
    {
        Result<IReadOnlyList<Guid>> result = await StoreAvailabilityScope.ResolveVendorBranchIdsAsync(
            new StoreBranches([CommerceBaselineFixtures.BranchA1]),
            CommerceBaselineFixtures.Store1,
            CommerceBaselineFixtures.BranchA1,
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal([CommerceBaselineFixtures.BranchA1], result.Value);
    }

    [Fact]
    public async Task Unauthorized_explicit_branch_is_not_replaced_by_the_store_branch()
    {
        Result<IReadOnlyList<Guid>> result = await StoreAvailabilityScope.ResolveVendorBranchIdsAsync(
            new StoreBranches([CommerceBaselineFixtures.BranchA1]),
            CommerceBaselineFixtures.Store1,
            CommerceBaselineFixtures.BranchA2Unauthorized,
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Stocks.BranchUnauthorized", result.Error.Code);
    }

    private sealed class StoreBranches(IReadOnlyList<Guid> branches) : ICustomerDirectoryApi
    {



        public Task<IReadOnlyList<Guid>> GetStoreVendorBranchIdsAsync(
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(storeId == CommerceBaselineFixtures.Store1 ? branches : []);

        public Task<Result<IReadOnlyList<CustomerStoreVendorBranch>>> GetStoreVendorBranchesAsync(
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<CustomerStoreVendorBranch>>(
            [
                .. (storeId == CommerceBaselineFixtures.Store1 ? branches : [])
                    .Select(branch => new CustomerStoreVendorBranch(branch, Guid.Empty))
            ]));

        public Task<bool> IsVendorAssignedToStoreAsync(
            Guid storeId,
            Guid vendorId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(false);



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
    
        Task<Result> ICustomerDirectoryApi.EnsureRegisteredCustomerAsync(Guid userId, string firstName, string lastName, string mobile, string nationalCode, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<IReadOnlyList<Guid>> ICustomerDirectoryApi.FindNearbyActiveStoreIdsAsync(Guid originStoreId, double radiusKilometers, int maxCandidates, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<IReadOnlyList<Guid>> ICustomerDirectoryApi.GetAssignedVendorIdsForStoreAsync(Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<IReadOnlyDictionary<Guid, string>> ICustomerDirectoryApi.GetStoreNamesAsync(IReadOnlyList<Guid> storeIds, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<IReadOnlyDictionary<Guid, string>>> ICustomerDirectoryApi.LookupCustomerNamesAsync(IReadOnlyList<Guid> customerIds, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<IReadOnlyDictionary<Guid, string>>> ICustomerDirectoryApi.LookupStoreNamesAsync(IReadOnlyList<Guid> storeIds, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<IReadOnlyList<Guid>>> ICustomerDirectoryApi.LookupStoreVendorBranchIdsAsync(Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
