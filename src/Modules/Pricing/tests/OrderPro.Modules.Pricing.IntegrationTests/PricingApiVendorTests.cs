using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.LookupVendors;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.ListActiveVendors;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.LookupVendorBranches;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetVendorDirectory;
using OrderPro.Modules.Pricing.Application.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Pricing.IntegrationTests;

public sealed class PricingApiVendorTests
{
    [Fact]
    public async Task GetVendorsAsyncMapsActiveAndInactiveVendorsInQueryOrder()
    {
        VendorDirectoryResponse active = new(Guid.NewGuid(), "001", "Alpha", true);
        VendorDirectoryResponse inactive = new(Guid.NewGuid(), "V-02", "Beta", false);
        using ServiceProvider services = CreateServices(
            Result.Success<IReadOnlyList<VendorDirectoryResponse>>([active, inactive]));
        var api = new PricingApi(new Mediator(services), NullLogger<PricingApi>.Instance);

        IReadOnlyList<VendorLookup> vendors = await api.GetVendorsAsync(TestContext.Current.CancellationToken);

        Assert.Collection(
            vendors,
            vendor => Assert.Equal(new VendorLookup(active.Id, "001", "Alpha", true), vendor),
            vendor => Assert.Equal(new VendorLookup(inactive.Id, "V-02", "Beta", false), vendor));
    }

    [Fact]
    public async Task GetVendorsAsyncReturnsEmptyListWhenQueryIsEmpty()
    {
        using ServiceProvider services = CreateServices(Result.Success<IReadOnlyList<VendorDirectoryResponse>>([]));
        var api = new PricingApi(new Mediator(services), NullLogger<PricingApi>.Instance);

        IReadOnlyList<VendorLookup> vendors = await api.GetVendorsAsync(TestContext.Current.CancellationToken);

        Assert.Empty(vendors);
    }

    [Fact]
    public async Task GetVendorsAsyncThrowsWithQueryErrorCode()
    {
        var error = Error.Problem("Vendors.LookupFailed", "Vendor lookup failed.");
        using ServiceProvider services = CreateServices(Result.Failure<IReadOnlyList<VendorDirectoryResponse>>(error));
        var api = new PricingApi(new Mediator(services), NullLogger<PricingApi>.Instance);

        InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => api.GetVendorsAsync(TestContext.Current.CancellationToken));

        Assert.Equal(error.Code, exception.Message);
    }

    [Fact]
    public async Task Customer_catalog_operations_preserve_permissions_and_query_results()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var catalog = new VendorCatalog();
        using ServiceProvider services = new ServiceCollection()
            .AddSingleton<IRequestHandler<LookupVendorsQuery, Result<IReadOnlyList<VendorLookupResponse>>>>(catalog)
            .AddSingleton<IRequestHandler<LookupVendorBranchesQuery, Result<IReadOnlyList<VendorBranchLookupResponse>>>>(catalog)
            .AddSingleton<IRequestHandler<ListActiveVendorsQuery, Result<IReadOnlyList<ActiveVendorResponse>>>>(catalog)
            .BuildServiceProvider();
        var context = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        var api = new PricingApi(new Mediator(services), NullLogger<PricingApi>.Instance, new OrderPro.Modules.Pricing.Infrastructure.Identity.PricingCaller(context));
        Assert.True((await api.LookupVendorsAsync([catalog.Vendor], ct)).IsFailure);
        var identity = new ClaimsIdentity("fixture");
        context.HttpContext.User = new ClaimsPrincipal(identity);
        Assert.True((await api.ListActiveVendorsAsync(ct)).IsFailure);
        Assert.Equal(catalog.Branch, Assert.Single((await api.LookupVendorsAsync([catalog.Vendor], ct)).Value).BranchId);
        Assert.Equal(catalog.Vendor, Assert.Single(await api.LookupVendorBranchesAsync([catalog.Branch], ct)).VendorId);
        identity.AddClaim(new Claim("permission", "customer-pricing:read"));
        Assert.Equal("/vendor.png", Assert.Single((await api.ListActiveVendorsAsync(ct)).Value).ImagePath);
    }

    private sealed class VendorCatalog :
        IRequestHandler<LookupVendorsQuery, Result<IReadOnlyList<VendorLookupResponse>>>,
        IRequestHandler<LookupVendorBranchesQuery, Result<IReadOnlyList<VendorBranchLookupResponse>>>,
        IRequestHandler<ListActiveVendorsQuery, Result<IReadOnlyList<ActiveVendorResponse>>>
    {
        public Guid Vendor { get; } = Guid.NewGuid();
        public Guid Branch { get; } = Guid.NewGuid();

        public Task<Result<IReadOnlyList<VendorLookupResponse>>> Handle(LookupVendorsQuery request, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success<IReadOnlyList<VendorLookupResponse>>([new(request.VendorIds.Single(), "Vendor", Branch, "Branch")]));

        public Task<Result<IReadOnlyList<VendorBranchLookupResponse>>> Handle(LookupVendorBranchesQuery request, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success<IReadOnlyList<VendorBranchLookupResponse>>([new(request.Ids.Single(), "Branch", "B", Vendor, "Vendor", true)]));

        public Task<Result<IReadOnlyList<ActiveVendorResponse>>> Handle(ListActiveVendorsQuery request, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success<IReadOnlyList<ActiveVendorResponse>>([new(Vendor, "Vendor", "/vendor.png")]));
    }

    private static ServiceProvider CreateServices(Result<IReadOnlyList<VendorDirectoryResponse>> result) =>
        new ServiceCollection()
            .AddSingleton<IRequestHandler<GetVendorDirectoryQuery, Result<IReadOnlyList<VendorDirectoryResponse>>>>(
                new VendorDirectoryHandler(result))
            .BuildServiceProvider();

    private sealed class VendorDirectoryHandler(Result<IReadOnlyList<VendorDirectoryResponse>> result)
        : IRequestHandler<GetVendorDirectoryQuery, Result<IReadOnlyList<VendorDirectoryResponse>>>
    {
        public Task<Result<IReadOnlyList<VendorDirectoryResponse>>> Handle(
            GetVendorDirectoryQuery request,
            CancellationToken cancellationToken)
        {
            Assert.Equal(TestContext.Current.CancellationToken, cancellationToken);
            return Task.FromResult(result);
        }
    }
}
