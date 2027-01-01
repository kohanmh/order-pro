using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.TaxRates;

namespace OrderPro.Modules.Catalog.UnitTests.CommerceBaseline;

/// <summary>
/// Desired-rule diagnostics. These assertions describe the target contract, not
/// a locked "correct" current mismatch. Run separately from allowed-behavior tests.
/// </summary>
public sealed class CommerceBaselineDesiredRuleGapTests
{
    [Fact]
    public void Diagnostic_catalog_display_net_should_match_checkout_whole_rial_net_for_1000_at_10_percent()
    {
        decimal displayNet = TaxPolicy.NetFromGross(1000m, 10m);
        decimal checkoutNet = decimal.Round(1000m * 100m / 110m, 0, MidpointRounding.AwayFromZero);

        Assert.Equal(checkoutNet, displayNet);
    }

    [Fact]
    public async Task Diagnostic_failed_category_grant_must_not_become_an_empty_allowed_set()
    {
        Result<HashSet<Guid>?> scope = await UserCategoryScope.ExpandAsync(
            new FailedGrant(),
            repository: null!,
            CommerceBaselineFixtures.CustomerA,
            CancellationToken.None);

        Assert.True(scope.IsFailure);
    }

    private sealed class FailedGrant : IUserProductAccess
    {
        public Task<Result<ProductCategoryGrant>> GetAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Failure<ProductCategoryGrant>(
                Error.Problem("Catalog.CategoryGrantUnavailable", "دسترسی دسته در دسترس نیست.")));
    }
}
