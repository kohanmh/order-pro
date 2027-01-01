using OrderPro.Modules.Catalog.Application.Products.Queries.GetActiveOwnedProducts;
using System.Reflection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Products.Queries;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProductLookups;
using OrderPro.Modules.Catalog.Application.Products.Queries.LookupProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.SearchProducts;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class ProductVendorEnrichmentTests
{
    private static readonly string[] ExpectedNames = ["Inactive", "Inactive", "", "Branchless"];
    private static readonly string[] MissingName = [""];

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Enriches_one_batch_and_preserves_partial_matches_and_order(bool search)
    {
        var inactive = Guid.NewGuid();
        var branchless = Guid.NewGuid();
        var missing = Guid.NewGuid();
        var nextPageOnly = Guid.NewGuid();
        ProductSearchRow[] products =
            [Product(inactive), Product(inactive), Product(missing), Product(branchless), Product(nextPageOnly)];
        var repository = new ProductsRepository(products);
        CancellationToken token = TestContext.Current.CancellationToken;
        IPricingQueryApi api = DispatchProxy.Create<IPricingQueryApi, PricingLookup>();
        var pricing = (PricingLookup)api;
        pricing.Respond = (ids, cancellationToken) =>
        {
            Assert.Equal(1, repository.Reads);
            Assert.Equal(token, cancellationToken);
            Assert.Equal(new[] { inactive, missing, branchless }, ids);
            return Result.Success<IReadOnlyList<PricingVendorProfile>>(
                [new(branchless, "Branchless", null), new(inactive, "Inactive", null)]);
        };

        if (search)
        {
            Result<SearchProductsResponse> result = await Search(repository, api, limit: 4, token);
            Assert.True(result.IsSuccess);
            Assert.True(result.Value.HasNextPage);
            Assert.Equal(new ProductSearchCursor(products[3].CreatedAtUtc, products[3].Id).Encode(), result.Value.NextCursor);
            Assert.Equal(5, repository.Filter?.Take);
            Assert.Equal(products.Take(4).Select(row => row.Id), result.Value.Items.Select(row => row.Id));
            Assert.Equal(ExpectedNames, result.Value.Items.Select(row => row.VendorName));
        }
        else
        {
            Result<IReadOnlyList<ProductLookupResponse>> result = await Lookup(repository, api, token);
            Assert.True(result.IsSuccess);
            Assert.Equal(products.Take(4).Select(row => row.Id), result.Value.Select(row => row.Id));
            Assert.Equal(ExpectedNames, result.Value.Select(row => row.VendorName));
        }

        Assert.Equal(1, repository.Reads);
        Assert.Equal(1, pricing.Calls);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public async Task Empty_results_and_products_without_vendor_ids_skip_pricing(bool search, bool empty)
    {
        var repository = new ProductsRepository(empty ? [] : [Product(null)]);
        IPricingQueryApi api = DispatchProxy.Create<IPricingQueryApi, PricingLookup>();
        CancellationToken token = TestContext.Current.CancellationToken;

        if (search)
        {
            Result<SearchProductsResponse> result = await Search(repository, api, limit: 4, token);
            Assert.True(result.IsSuccess);
            Assert.False(result.Value.HasNextPage);
            Assert.Null(result.Value.NextCursor);
            Assert.Equal(empty ? [] : MissingName, result.Value.Items.Select(row => row.VendorName));
        }
        else
        {
            Result<IReadOnlyList<ProductLookupResponse>> result = await Lookup(repository, api, token);
            Assert.True(result.IsSuccess);
            Assert.Equal(empty ? [] : MissingName, result.Value.Select(row => row.VendorName));
        }

        Assert.Equal(0, ((PricingLookup)api).Calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Propagates_the_original_pricing_failure(bool search)
    {
        var repository = new ProductsRepository([Product(Guid.NewGuid())]);
        IPricingQueryApi api = DispatchProxy.Create<IPricingQueryApi, PricingLookup>();
        var error = Error.Problem("Pricing.Unavailable", "Vendor profiles unavailable.");
        ((PricingLookup)api).Respond = (_, _) => Result.Failure<IReadOnlyList<PricingVendorProfile>>(error);
        CancellationToken token = TestContext.Current.CancellationToken;

        Result result = search ? await Search(repository, api, 4, token) : await Lookup(repository, api, token);

        Assert.True(result.IsFailure);
        Assert.Equal(error, result.Error);
        Assert.Equal(1, ((PricingLookup)api).Calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Propagates_cancellation_from_pricing(bool search)
    {
        var repository = new ProductsRepository([Product(Guid.NewGuid())]);
        IPricingQueryApi api = DispatchProxy.Create<IPricingQueryApi, PricingLookup>();
        using var cancellation = new CancellationTokenSource();
        ((PricingLookup)api).Respond = (_, token) =>
        {
            Assert.Equal(cancellation.Token, token);
            cancellation.Cancel();
            throw new OperationCanceledException(token);
        };

        OperationCanceledException exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => search ? Search(repository, api, 4, cancellation.Token) : Lookup(repository, api, cancellation.Token));

        Assert.Equal(cancellation.Token, exception.CancellationToken);
    }

    private static ProductSearchRow Product(Guid? vendor) =>
        new(Guid.NewGuid(), "Product", null, null, vendor, null, null, 0, DateTime.UnixEpoch, null);

    private static Task<Result<SearchProductsResponse>> Search(
        ProductsRepository repository, IPricingQueryApi api, int limit, CancellationToken token) =>
        new SearchProductsQueryHandler(repository, new ThrowingProductCards(), api,
            new UnusedAccess(), new SearchProductsImageTests.FakeStorage())
            .Handle(new SearchProductsQuery(null, false, limit, null, Guid.Empty), token);

    private static Task<Result<IReadOnlyList<ProductLookupResponse>>> Lookup(
        ProductsRepository repository, IPricingQueryApi api, CancellationToken token) =>
        new LookupProductsQueryHandler(repository, api, new SearchProductsImageTests.FakeStorage())
            .Handle(new LookupProductsQuery([Guid.NewGuid()]), token);

    private sealed class UnusedAccess : IUserProductAccess
    {
        public Task<Result<ProductCategoryGrant>> GetAsync(Guid userId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class ProductsRepository(ProductSearchRow[] products) : IProductLookupQueryRepository
    {
        public int Reads { get; private set; }
        public ProductSearchFilter? Filter { get; private set; }

        public Task<IReadOnlyList<ProductSearchRow>> SearchAsync(ProductSearchFilter filter, CancellationToken cancellationToken)
        {
            Reads++;
            Filter = filter;
            return Task.FromResult<IReadOnlyList<ProductSearchRow>>(products);
        }

        public Task<IReadOnlyList<ProductLookupRow>> LookupAsync(Guid[] ids, CancellationToken cancellationToken)
        {
            Reads++;
            return Task.FromResult<IReadOnlyList<ProductLookupRow>>(
                [.. products.Take(4).Select(row =>
                    new ProductLookupRow(row.Id, row.Name, "", "", 0, null, row.VendorId, null, null, 0, true, null))]);
        }

        public Task<List<ProductLookupItemResponse>> GetProductLookupsAsync(Guid[] ids, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Guid[]> GetProductsWithoutCategoryAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    
        Task<IReadOnlyList<OwnedProductResponse>> IProductLookupQueryRepository.GetActiveOwnedProductsAsync(Guid[] vendorIds, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    #pragma warning disable CA1852 // DispatchProxy generates a subclass at runtime.
    internal class PricingLookup : DispatchProxy
    #pragma warning restore CA1852
    {
        public int Calls { get; private set; }
        public Func<IReadOnlyCollection<Guid>, CancellationToken, Result<IReadOnlyList<PricingVendorProfile>>> Respond { get; set; } =
            (_, _) => throw new InvalidOperationException("Unexpected Pricing call.");

        protected override object Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Assert.Equal(nameof(IPricingQueryApi.LookupVendorProfilesAsync), targetMethod?.Name);
            Assert.NotNull(args);
            Calls++;
            return Task.FromResult(Respond((IReadOnlyCollection<Guid>)args[0]!, (CancellationToken)args[1]!));
        }
    }
}
