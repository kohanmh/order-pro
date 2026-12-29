using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.LookupVendorProfiles;
using OrderPro.Modules.Pricing.Infrastructure.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Pricing.ContractTests;

public sealed class VendorProfileLookupTests
{
    [Fact]
    public async Task Maps_partial_batch_with_duplicate_ids_even_without_an_http_context()
    {
        var inactive = Guid.NewGuid();
        var branchless = Guid.NewGuid();
        var missing = Guid.NewGuid();
        Guid[] ids = [inactive, missing, inactive, branchless];
        CancellationToken token = TestContext.Current.CancellationToken;
        using ServiceProvider services = CreateServices((query, cancellationToken) =>
        {
            Assert.Equal(ids, query.VendorIds);
            Assert.Equal(token, cancellationToken);
            return Result.Success<IReadOnlyList<VendorProfileResponse>>(
                [new(inactive, "Inactive vendor", null), new(branchless, "Branchless vendor", "/branchless.png")]);
        });

        Result<IReadOnlyList<PricingVendorProfile>> result =
            await CreateApi(services).LookupVendorProfilesAsync(ids, token);

        Assert.True(result.IsSuccess);
        Assert.Collection(result.Value,
            item => Assert.Equal(new PricingVendorProfile(inactive, "Inactive vendor", null), item),
            item => Assert.Equal(new PricingVendorProfile(branchless, "Branchless vendor", "/branchless.png"), item));
    }

    [Fact]
    public async Task No_matches_returns_success_with_an_empty_collection()
    {
        using ServiceProvider services = CreateServices((_, _) =>
            Result.Success<IReadOnlyList<VendorProfileResponse>>([]));

        Result<IReadOnlyList<PricingVendorProfile>> result = await CreateApi(services)
            .LookupVendorProfilesAsync([Guid.NewGuid()], TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task Empty_input_does_not_dispatch_the_application_query()
    {
        using ServiceProvider services = CreateServices((_, _) =>
            throw new InvalidOperationException("The application query must not run."));

        Result<IReadOnlyList<PricingVendorProfile>> result = await CreateApi(services)
            .LookupVendorProfilesAsync([], TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task Returns_the_original_application_error()
    {
        var error = Error.Problem("Pricing.ProfileUnavailable", "Vendor profiles are unavailable.");
        using ServiceProvider services = CreateServices((_, _) =>
            Result.Failure<IReadOnlyList<VendorProfileResponse>>(error));

        Result<IReadOnlyList<PricingVendorProfile>> result = await CreateApi(services)
            .LookupVendorProfilesAsync([Guid.NewGuid()], TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(error, result.Error);
    }

    [Fact]
    public async Task Infrastructure_exception_escapes_unchanged()
    {
        var exception = new InvalidOperationException("Vendor profile read failed.");
        using ServiceProvider services = CreateServices((_, _) => throw exception);

        InvalidOperationException thrown = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateApi(services).LookupVendorProfilesAsync([Guid.NewGuid()], TestContext.Current.CancellationToken));

        Assert.Same(exception, thrown);
    }

    [Fact]
    public async Task Cancellation_from_the_application_query_propagates()
    {
        using var cancellation = new CancellationTokenSource();
        using ServiceProvider services = CreateServices((_, token) =>
        {
            Assert.Equal(cancellation.Token, token);
            cancellation.Cancel();
            token.ThrowIfCancellationRequested();
            return Result.Success<IReadOnlyList<VendorProfileResponse>>([]);
        });

        OperationCanceledException thrown = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CreateApi(services).LookupVendorProfilesAsync([Guid.NewGuid()], cancellation.Token));

        Assert.Equal(cancellation.Token, thrown.CancellationToken);
    }

    private static PricingApi CreateApi(IServiceProvider services) =>
        new PricingApi(new Mediator(services), NullLogger<PricingApi>.Instance);

    private static ServiceProvider CreateServices(
        Func<LookupVendorProfilesQuery, CancellationToken, Result<IReadOnlyList<VendorProfileResponse>>> handle) =>
        new ServiceCollection()
            .AddSingleton<IRequestHandler<LookupVendorProfilesQuery, Result<IReadOnlyList<VendorProfileResponse>>>>(
                new VendorProfileHandler(handle))
            .BuildServiceProvider();

    private sealed class VendorProfileHandler(
        Func<LookupVendorProfilesQuery, CancellationToken, Result<IReadOnlyList<VendorProfileResponse>>> handle)
        : IRequestHandler<LookupVendorProfilesQuery, Result<IReadOnlyList<VendorProfileResponse>>>
    {
        public Task<Result<IReadOnlyList<VendorProfileResponse>>> Handle(
            LookupVendorProfilesQuery request, CancellationToken cancellationToken) =>
            Task.FromResult(handle(request, cancellationToken));
    }
}
