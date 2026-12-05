using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetVendorDirectory;
using OrderPro.Modules.Pricing.Infrastructure.PublicApi;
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
