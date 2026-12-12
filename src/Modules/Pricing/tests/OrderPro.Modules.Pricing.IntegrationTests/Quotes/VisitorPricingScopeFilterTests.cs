using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.PublicApi;
using OrderPro.Modules.Pricing.Application.Abstractions.FieldSales;
using OrderPro.Modules.Pricing.Domain;

namespace OrderPro.Modules.Pricing.IntegrationTests.Quotes;

public sealed class VisitorPricingScopeFilterTests
{
    private static readonly Guid SubjectId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid VisitorBranch = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid AllowedProduct = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid DeniedProduct = Guid.Parse("44444444-4444-4444-4444-444444444444");

    [Fact]
    public async Task Visitor_session_returns_branch_and_restricted_products()
    {
        var fieldSales = new FakeFieldSales(
            FieldSalesVisitorScopeStatus.Available,
            new FieldSalesVisitorScope(
                Restricted: true,
                SalesLineId: Guid.NewGuid(),
                VendorBranchId: VisitorBranch,
                ProductIds: new HashSet<Guid> { AllowedProduct }));

        Result<(Guid? Branch, IReadOnlySet<Guid>? Products)> filters =
            await VisitorPricingScope.ResolveFiltersAsync(
                isVisitorSession: true,
                SubjectId,
                fieldSales,
                TestContext.Current.CancellationToken);

        Assert.True(filters.IsSuccess);
        Assert.Equal(VisitorBranch, filters.Value.Branch);
        Assert.NotNull(filters.Value.Products);
        Assert.Contains(AllowedProduct, filters.Value.Products);
        Assert.DoesNotContain(DeniedProduct, filters.Value.Products);
    }

    [Fact]
    public async Task System_call_skips_visitor_filters_matching_PricingApi_defaults()
    {
        var fieldSales = new FakeFieldSales(
            FieldSalesVisitorScopeStatus.Available,
            new FieldSalesVisitorScope(
                Restricted: true,
                SalesLineId: Guid.NewGuid(),
                VendorBranchId: VisitorBranch,
                ProductIds: new HashSet<Guid> { AllowedProduct }));

        Result<(Guid? Branch, IReadOnlySet<Guid>? Products)> filters =
            await VisitorPricingScope.ResolveFiltersAsync(
                isVisitorSession: false,
                Guid.Empty,
                fieldSales,
                TestContext.Current.CancellationToken);

        Assert.True(filters.IsSuccess);
        Assert.Null(filters.Value.Branch);
        Assert.Null(filters.Value.Products);
        Assert.Equal(0, fieldSales.Calls);
    }

    [Fact]
    public async Task Visitor_session_with_empty_subject_fails()
    {
        var fieldSales = new FakeFieldSales(FieldSalesVisitorScopeStatus.Unavailable, scope: null);

        Result<(Guid? Branch, IReadOnlySet<Guid>? Products)> filters =
            await VisitorPricingScope.ResolveFiltersAsync(
                isVisitorSession: true,
                Guid.Empty,
                fieldSales,
                TestContext.Current.CancellationToken);

        Assert.True(filters.IsFailure);
        Assert.Equal(PricingErrors.VisitorSalesScopeUnavailable.Code, filters.Error.Code);
    }

    private sealed class FakeFieldSales(
        FieldSalesVisitorScopeStatus status,
        FieldSalesVisitorScope? scope) : IFieldSalesApi
    {
        public int Calls { get; private set; }

        public Task<FieldSalesVisitorScopeLookup> GetVisitorSalesScopeAsync(
            Guid subjectId,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(new FieldSalesVisitorScopeLookup(status, scope));
        }
    }
}
