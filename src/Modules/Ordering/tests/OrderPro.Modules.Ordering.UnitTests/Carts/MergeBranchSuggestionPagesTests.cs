using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;
using OrderPro.Modules.Ordering.Domain;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class MergeBranchSuggestionPagesTests
{
    [Fact]
    public void Keeps_healthy_branch_suggestions_when_sibling_is_unavailable()
    {
        CartDiscountSuggestionResponse healthy = SampleSuggestion();
        var healthyBranch = Guid.NewGuid();
        var failedBranch = Guid.NewGuid();

        Result<CartDiscountSuggestionsPageResponse> merged =
            GetCartDiscountSuggestionsQueryHandler.MergeBranchSuggestionPages(
            [
                CartDiscountSuggestionsPageResponse.Ok([healthy]),
                CartDiscountSuggestionsPageResponse.Unavailable()
            ],
            [healthyBranch, failedBranch]);

        Assert.True(merged.IsSuccess);
        Assert.Equal(CartDiscountSuggestionsPageResponse.StatusOk, merged.Value.Status);
        Assert.Single(merged.Value.Suggestions);
        Assert.Equal(healthy.SuggestionId, merged.Value.Suggestions[0].SuggestionId);
        Assert.Equal(failedBranch, Assert.Single(merged.Value.FailedVendorBranchIds));
    }

    [Fact]
    public void All_unavailable_stays_unavailable()
    {
        var firstBranch = Guid.NewGuid();
        var secondBranch = Guid.NewGuid();
        Result<CartDiscountSuggestionsPageResponse> merged =
            GetCartDiscountSuggestionsQueryHandler.MergeBranchSuggestionPages(
            [
                CartDiscountSuggestionsPageResponse.Unavailable(),
                CartDiscountSuggestionsPageResponse.Unavailable()
            ],
            [firstBranch, secondBranch]);

        Assert.True(merged.IsSuccess);
        Assert.Equal(CartDiscountSuggestionsPageResponse.StatusUnavailable, merged.Value.Status);
        Assert.Empty(merged.Value.Suggestions);
        Assert.Equal([firstBranch, secondBranch], merged.Value.FailedVendorBranchIds);
    }

    [Fact]
    public void Failure_only_surfaces_when_no_usable_branch()
    {
        Result<CartDiscountSuggestionsPageResponse> merged =
            GetCartDiscountSuggestionsQueryHandler.MergeBranchSuggestionPages(
            [
                Result.Failure<CartDiscountSuggestionsPageResponse>(OrderingErrors.ProductOfferResolutionFailed),
                CartDiscountSuggestionsPageResponse.Unavailable()
            ],
            [Guid.NewGuid(), Guid.NewGuid()]);

        Assert.True(merged.IsFailure);
        Assert.Equal(OrderingErrors.ProductOfferResolutionFailed.Code, merged.Error.Code);
    }

    [Fact]
    public void Healthy_branch_wins_over_sibling_failure()
    {
        CartDiscountSuggestionResponse healthy = SampleSuggestion();
        var failedBranch = Guid.NewGuid();
        var healthyBranch = Guid.NewGuid();

        Result<CartDiscountSuggestionsPageResponse> merged =
            GetCartDiscountSuggestionsQueryHandler.MergeBranchSuggestionPages(
            [
                Result.Failure<CartDiscountSuggestionsPageResponse>(OrderingErrors.ProductOfferResolutionFailed),
                CartDiscountSuggestionsPageResponse.Ok([healthy])
            ],
            [failedBranch, healthyBranch]);

        Assert.True(merged.IsSuccess);
        Assert.Equal(CartDiscountSuggestionsPageResponse.StatusOk, merged.Value.Status);
        Assert.Single(merged.Value.Suggestions);
        Assert.Equal(failedBranch, Assert.Single(merged.Value.FailedVendorBranchIds));
    }

    [Fact]
    public void Keeps_blocked_items_when_sibling_is_unavailable()
    {
        var blockedBranch = Guid.NewGuid();
        var failedBranch = Guid.NewGuid();
        var blockedItem = new CartDiscountSuggestionBlockedItemResponse(Guid.NewGuid(), Guid.NewGuid());

        Result<CartDiscountSuggestionsPageResponse> merged =
            GetCartDiscountSuggestionsQueryHandler.MergeBranchSuggestionPages(
            [
                CartDiscountSuggestionsPageResponse.Blocked([blockedItem]),
                CartDiscountSuggestionsPageResponse.Unavailable()
            ],
            [blockedBranch, failedBranch]);

        Assert.True(merged.IsSuccess);
        Assert.Equal(CartDiscountSuggestionsPageResponse.StatusBlocked, merged.Value.Status);
        Assert.Empty(merged.Value.Suggestions);
        Assert.Equal(blockedItem.CartItemId, Assert.Single(merged.Value.BlockedItems).CartItemId);
        Assert.Equal(failedBranch, Assert.Single(merged.Value.FailedVendorBranchIds));
    }

    [Fact]
    public void Empty_ok_branch_stays_ok_when_sibling_is_unavailable()
    {
        var healthyBranch = Guid.NewGuid();
        var failedBranch = Guid.NewGuid();

        Result<CartDiscountSuggestionsPageResponse> merged =
            GetCartDiscountSuggestionsQueryHandler.MergeBranchSuggestionPages(
            [
                CartDiscountSuggestionsPageResponse.Ok([]),
                CartDiscountSuggestionsPageResponse.Unavailable()
            ],
            [healthyBranch, failedBranch]);

        Assert.True(merged.IsSuccess);
        Assert.Equal(CartDiscountSuggestionsPageResponse.StatusOk, merged.Value.Status);
        Assert.Empty(merged.Value.Suggestions);
        Assert.Equal(failedBranch, Assert.Single(merged.Value.FailedVendorBranchIds));
    }

    private static CartDiscountSuggestionResponse SampleSuggestion() =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "کالا",
            "sku",
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            2,
            1,
            1000,
            10m,
            100,
            900,
            0,
            0,
            12,
            "rv",
            [],
            []);
}
