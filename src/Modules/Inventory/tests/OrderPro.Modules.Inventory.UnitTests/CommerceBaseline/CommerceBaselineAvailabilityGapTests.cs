using System.Reflection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.Application.Stocks.Queries;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.Shared;

namespace OrderPro.Modules.Inventory.UnitTests.CommerceBaseline;

public sealed class CommerceBaselineDesiredRuleGapAvailabilityTests
{
    [Fact]
    public async Task Diagnostic_unauthorized_branch_availability_must_fail_instead_of_returning_zero()
    {
        IStocksQueryRepository repository = DispatchProxy.Create<IStocksQueryRepository, UnexpectedCall>();
        ICustomerDirectoryApi customers = DispatchProxy.Create<ICustomerDirectoryApi, AssignedBranch>();
        ICatalogProductDirectoryApi catalog = DispatchProxy.Create<ICatalogProductDirectoryApi, UnexpectedCall>();
        var handler = new GetStoreProductAvailabilityQueryHandler(repository, customers, catalog, new SellableStockRequestCache());
        Result<StoreProductAvailabilityResponse> result = await handler.Handle(
            new GetStoreProductAvailabilityQuery(CommerceBaselineFixtures.Product1, CommerceBaselineFixtures.Store1,
                CommerceBaselineFixtures.BranchA2Unauthorized), CancellationToken.None);
        Assert.True(result.IsFailure);
        Assert.Equal("Stocks.BranchUnauthorized", result.Error.Code);
    }

#pragma warning disable CA1515
    public class UnexpectedCall : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            throw new InvalidOperationException(targetMethod?.Name);
    }

    public class AssignedBranch : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod?.Name == nameof(ICustomerDirectoryApi.GetStoreVendorBranchesAsync)
                ? Task.FromResult(Result.Success<IReadOnlyList<CustomerStoreVendorBranch>>(
                    [new CustomerStoreVendorBranch(CommerceBaselineFixtures.BranchA1, Guid.NewGuid())]))
                : throw new InvalidOperationException(targetMethod?.Name);
    }
#pragma warning restore CA1515
}