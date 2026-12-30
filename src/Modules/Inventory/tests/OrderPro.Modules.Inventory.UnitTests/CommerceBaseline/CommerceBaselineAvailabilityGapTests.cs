using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.Shared;

namespace OrderPro.Modules.Inventory.UnitTests.CommerceBaseline;

public sealed class CommerceBaselineDesiredRuleGapAvailabilityTests
{
    [Fact]
    public async Task Diagnostic_unauthorized_branch_availability_must_fail_instead_of_returning_zero()
    {
        var handler = new GetStoreProductAvailabilityQueryHandler(
            new UnusedConnections(),
            new StoreBranches([CommerceBaselineFixtures.BranchA1]),
            new UnusedCatalog(),
            new SellableStockRequestCache());

        Result<StoreProductAvailabilityResponse> result = await handler.Handle(
            new GetStoreProductAvailabilityQuery(
                CommerceBaselineFixtures.Product1,
                CommerceBaselineFixtures.Store1,
                CommerceBaselineFixtures.BranchA2Unauthorized),
            CancellationToken.None);

        Assert.True(result.IsFailure);
    }

    private sealed class UnusedCatalog : ICatalogApi
    {
        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId, Guid customerId, Guid storeId, Guid userId, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("catalog");

        public Task<ImportCatalogProductsResponse> ImportProductsAsync(
            ImportCatalogProductsRequest request, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("catalog");

        public Task<ImportCatalogBrandsResponse> ImportBrandsAsync(
            ImportCatalogBrandsRequest request, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("catalog");

        public Task<ImportCatalogCategoriesResponse> ImportCategoriesAsync(
            ImportCatalogCategoriesRequest request, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("catalog");

        public Task<ImportCatalogProductCategoriesResponse> ImportProductCategoriesAsync(
            ImportCatalogProductCategoriesRequest request, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("catalog");

        public Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(
            IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Availability diagnostics must not look up catalog for an unauthorized branch.");
    }

    private sealed class UnusedConnections : IDbConnectionFactory
    {
        public ValueTask<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Availability diagnostics must not open SQL for an unauthorized branch.");
    }

    private sealed class StoreBranches(IReadOnlyList<Guid> branches) : ICustomerApi
    {
        public Task<IReadOnlyList<Guid>> GetStoreVendorBranchIdsAsync(Guid storeId, CancellationToken cancellationToken = default) =>
            Task.FromResult(branches);
        public Task<Result<IReadOnlyList<CustomerStoreVendorBranch>>> GetStoreVendorBranchesAsync(Guid storeId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<CustomerStoreVendorBranch>>(
            [
                .. branches.Select(branch => new CustomerStoreVendorBranch(branch, Guid.Empty))
            ]));
        public Task<ImportCustomersResponse> ImportCustomersAsync(ImportCustomersRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ImportStoresResponse> ImportStoresAsync(ImportStoresRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ImportStoreVendorBranchesResponse> ImportStoreVendorBranchesAsync(ImportStoreVendorBranchesRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> IsVendorAssignedToStoreAsync(Guid storeId, Guid vendorId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> IsStoreAccessibleAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<CustomerStorefrontAudienceLookup> GetStorefrontAudienceAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetAssignedCustomerCategoryIdsAsync(Guid customerId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Guid>>([]);
        public Task<IReadOnlyList<Guid>> GetAssignedStoreCategoryIdsAsync(Guid storeId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Guid>>([]);
        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(IReadOnlyList<Guid> customerIds, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerCategoryNamesAsync(IReadOnlyList<Guid> customerCategoryIds, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
        public Task<IReadOnlyDictionary<Guid, string>> GetStoreCategoryNamesAsync(IReadOnlyList<Guid> storeCategoryIds, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
    }
}
