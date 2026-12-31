using OrderPro.Modules.Engagement.Infrastructure.Discounts.Queries;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class DiscountEvaluationContextTests
{
    [Fact]
    public void Empty_store_scope_does_not_become_unrestricted_vendor_filter()
    {
        var context = new DiscountEvaluationContext(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            [],
            [],
            [],
            [],
            [],
            [],
            null,
            null,
            new DateTime(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc),
            DiscountEvaluationPurpose.PromotionDiscovery,
            DiscountScopeState.Empty);

        DiscountSchemeScope scope = context.ToSchemeScope([], []);

        Assert.Equal(DiscountScopeState.Empty, scope.State);
        Assert.True(scope.FilterVendors);
        Assert.Empty(scope.VendorIds);
        Assert.NotEqual(DiscountScopeState.Unrestricted, scope.State);
    }

    [Fact]
    public void Resolved_scope_keeps_store_vendors_and_branches()
    {
        var vendorId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var context = new DiscountEvaluationContext(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            [Guid.NewGuid()],
            [Guid.NewGuid()],
            [],
            [new DiscountSupplyContext(vendorId, branchId)],
            [],
            [],
            null,
            null,
            new DateTime(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc),
            DiscountEvaluationPurpose.ProductCard,
            DiscountScopeState.Resolved);

        DiscountSchemeScope scope = context.ToSchemeScope([Guid.NewGuid()], []);

        Assert.Equal(DiscountScopeState.Resolved, scope.State);
        Assert.True(scope.FilterVendors);
        Assert.Equal([vendorId], scope.VendorIds);
        Assert.Equal([branchId], scope.VendorBranchIds);
    }

    [Fact]
    public void Assigned_vendors_are_used_when_branch_rows_lack_vendor_ids()
    {
        var vendorId = Guid.NewGuid();
        var context = new DiscountEvaluationContext(
            null,
            Guid.NewGuid(),
            Guid.NewGuid(),
            [],
            [],
            [],
            [new DiscountSupplyContext(Guid.Empty, Guid.NewGuid())],
            [],
            [],
            null,
            null,
            new DateTime(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc),
            DiscountEvaluationPurpose.AmazingCandidates,
            DiscountScopeState.Resolved,
            [vendorId]);

        Assert.Equal([vendorId], context.VendorIds);
    }

    [Fact]
    public void In_clause_batch_leaves_headroom_under_sql_server_parameter_limit()
    {
        Assert.True(
            DiscountSchemeQueryRepository.InClauseBatchSize + DiscountSchemeQueryRepository.InClauseReservedParameters
            <= DiscountSchemeQueryRepository.SqlServerMaxParameters);
        Assert.Equal(2000, DiscountSchemeQueryRepository.InClauseBatchSize);
    }
}
