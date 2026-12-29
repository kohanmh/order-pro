using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;
using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class CartSuggestionBranchGuardTests
{
    private static readonly Guid Assigned = Guid.Parse("10000000-0000-0000-0000-000000000005");
    private static readonly Guid Other = Guid.Parse("10000000-0000-0000-0000-000000000006");

    [Fact]
    public void Missing_branch_request_is_allowed()
    {
        Assert.Null(CartSuggestionBranchGuard.Validate(null, [Assigned], [Assigned]));
    }

    [Fact]
    public void Empty_branch_guid_is_rejected()
    {
        Assert.Equal(
            CartErrors.InvalidSuggestionBranch,
            CartSuggestionBranchGuard.Validate(Guid.Empty, [Assigned], [Assigned]));
    }

    [Fact]
    public void Unassigned_or_foreign_branch_is_rejected()
    {
        Assert.Equal(
            CartErrors.InvalidSuggestionBranch,
            CartSuggestionBranchGuard.Validate(Other, [Assigned], [Assigned]));
    }

    [Fact]
    public void Assigned_branch_missing_from_the_cart_is_rejected()
    {
        Assert.Equal(
            CartErrors.InvalidSuggestionBranch,
            CartSuggestionBranchGuard.Validate(Assigned, [Assigned], []));
    }

    [Fact]
    public void Assigned_branch_present_in_the_cart_is_accepted()
    {
        Assert.Null(CartSuggestionBranchGuard.Validate(Assigned, [Assigned], [Assigned]));
    }
}
