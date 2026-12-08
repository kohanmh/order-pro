using OrderPro.BuildingBlocks.Domain;
using System.Numerics;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;
using static OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions.GetCartDiscountSuggestionsQueryHandler;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class CartonShareSuggestionMathTests
{
    [Fact]
    public void Four_of_twelve_plus_ten_of_fifteen_is_exactly_one_carton()
    {
        (BigInteger num, BigInteger den) = PositiveFractionMath.Sum(
        [
            (4, 12),
            (10, 15)
        ]);
        Assert.Equal(0, PositiveFractionMath.Compare(num, den, 1.00m));
        Assert.Equal(1.00m, PositiveFractionMath.ToDisplayDecimal(num, den, 100));
    }

    [Fact]
    public void Four_of_twelve_plus_nine_of_fifteen_misses_one_carton()
    {
        (BigInteger num, BigInteger den) = PositiveFractionMath.Sum(
        [
            (4, 12),
            (9, 15)
        ]);
        Assert.True(PositiveFractionMath.Compare(num, den, 1.00m) < 0);
    }

    [Fact]
    public void Pieces_to_reach_accounts_for_other_products_exact_share()
    {
        (BigInteger otherNum, BigInteger otherDen) =
            PositiveFractionMath.Sum([(4, 12)]);
        int? needed = PositiveFractionMath.UnitsToReachMinimum(
            otherNum,
            otherDen,
            1.00m,
            15);
        Assert.Equal(10, needed);
    }

    [Fact]
    public void Display_rounding_does_not_change_engine_compare()
    {
        (BigInteger num, BigInteger den) = PositiveFractionMath.Sum(
        [
            (1, 3)
        ]);
        Assert.Equal(0.33m, PositiveFractionMath.ToDisplayDecimal(num, den, 100));
        Assert.Equal(1, PositiveFractionMath.Compare(num, den, 0.33m));
        Assert.True(PositiveFractionMath.Compare(num, den, 0.34m) < 0);
    }

    [Fact]
    public void Carton_plan_preserves_other_lines_of_the_same_product_and_ignores_other_branches()
    {
        var product = Guid.NewGuid();
        var vendor = Guid.NewGuid();
        var branch = Guid.NewGuid();
        Candidate first = Line(product, vendor, branch, 4, 12);
        Candidate second = Line(product, vendor, branch, 4, 12);
        Candidate unrelatedBranch = Line(product, vendor, Guid.NewGuid(), 4, 12);
        Candidate invalidPack = Line(product, vendor, branch, 20, 0);
        DiscountCartonVolumeCandidate scheme = Scheme([product], 1m, 1m);

        CandidateTargetPlan[] plans = GetCartDiscountSuggestionsQueryHandler.BuildCartonVolumeTargetPlans(
            [scheme], [invalidPack, first, second, unrelatedBranch], null, null);

        Assert.Equal(8, Assert.Single(plans, plan => plan.Candidate.ItemId == first.ItemId).TargetQuantity);
        Assert.Equal(8, Assert.Single(plans, plan => plan.Candidate.ItemId == second.ItemId).TargetQuantity);
        Assert.Equal(12, Assert.Single(plans, plan => plan.Candidate.ItemId == unrelatedBranch.ItemId).TargetQuantity);
        Assert.DoesNotContain(plans, plan => plan.Candidate.ItemId == invalidPack.ItemId);
    }

    [Fact]
    public void Carton_plan_rechecks_both_bounds_after_rounding_to_the_purchase_step()
    {
        var branch = Guid.NewGuid();
        var vendor = Guid.NewGuid();
        Candidate existing = Line(Guid.NewGuid(), vendor, branch, 4, 12);
        Candidate target = Line(Guid.NewGuid(), vendor, branch, 0, 12, packStep: 4);
        Guid[] products = [existing.Offer.ProductId, target.Offer.ProductId];
        var allowed = new HashSet<Guid> { target.Offer.ProductId };

        Assert.Empty(GetCartDiscountSuggestionsQueryHandler.BuildCartonVolumeTargetPlans(
            [Scheme(products, 0.75m, 0.80m)], [existing, target], branch, allowed));

        CandidateTargetPlan plan = Assert.Single(GetCartDiscountSuggestionsQueryHandler.BuildCartonVolumeTargetPlans(
            [Scheme(products, 0.75m, null)], [existing, target], branch, allowed));
        Assert.Equal(target.ItemId, plan.Candidate.ItemId);
        Assert.Equal(8, plan.TargetQuantity);
        Assert.Equal(0.333m, plan.CurrentCartonShare);
    }


    [Fact]
    public void Carton_plan_respects_the_offer_minimum_and_quantity_cap()
    {
        var vendor = Guid.NewGuid();
        var branch = Guid.NewGuid();
        Candidate existing = Line(Guid.NewGuid(), vendor, branch, 4, 12);
        Candidate target = Line(Guid.NewGuid(), vendor, branch, 0, 12, packStep: 4);
        DiscountCartonVolumeCandidate scheme = Scheme([existing.Offer.ProductId, target.Offer.ProductId], 0.75m, null);
        var allowed = new HashSet<Guid> { target.Offer.ProductId };

        Candidate higherMinimum = target with { Quantity = 12 };
        CandidateTargetPlan plan = Assert.Single(GetCartDiscountSuggestionsQueryHandler.BuildCartonVolumeTargetPlans(
            [scheme], [existing, higherMinimum], branch, allowed));
        Assert.Equal(12, plan.TargetQuantity);

        Candidate capped = target with { Facts = target.Facts with { MaxOrderQuantity = 6 } };
        Assert.Empty(GetCartDiscountSuggestionsQueryHandler.BuildCartonVolumeTargetPlans(
            [scheme], [existing, capped], branch, allowed));
    }

    [Fact]
    public void Carton_plan_keeps_nearer_and_higher_tiers_until_quote_validation()
    {
        var vendor = Guid.NewGuid();
        var branch = Guid.NewGuid();
        Candidate existing = Line(Guid.NewGuid(), vendor, branch, 4, 12);
        Candidate target = Line(Guid.NewGuid(), vendor, branch, 0, 12);
        DiscountCartonVolumeCandidate scheme = new(
            Guid.NewGuid(),
            "Carton volume",
            [existing.Offer.ProductId, target.Offer.ProductId],
            [
                new DiscountCartonVolumeTier(0.75m, 1.00m, 0m, 4m),
                new DiscountCartonVolumeTier(1.50m, null, 0m, 6m)
            ]);

        CandidateTargetPlan[] plans = GetCartDiscountSuggestionsQueryHandler.BuildCartonVolumeTargetPlans(
            [scheme], [existing, target], branch, new HashSet<Guid> { target.Offer.ProductId });

        Assert.Equal(2, plans.Count(plan => plan.Candidate.ItemId == target.ItemId));
        Assert.Contains(plans, plan => plan.TargetQuantity == 5);
        Assert.Contains(plans, plan => plan.TargetQuantity == 14);
    }

    [Fact]
    public void Twenty_two_distinct_packs_produce_the_reference_target_in_both_orders()
    {
        int[] sizes = [2, 3, 5, 7, 11, 13, 17, 19, 23, 29, 31, 37, 41, 43, 47, 53, 59, 61, 67, 71, 73, 79];
        BigInteger denominator = sizes.Aggregate(BigInteger.One, (product, size) => product * size);
        BigInteger numerator = sizes.Aggregate(BigInteger.Zero, (sum, size) => sum + denominator / size);
        decimal displayedShare = (decimal)((2000 * numerator + denominator) / (2 * denominator)) / 1000m;
        int expectedPieces = (int)(((2 * denominator - numerator) * 100 + denominator - 1) / denominator);

        var vendor = Guid.NewGuid();
        var branch = Guid.NewGuid();
        Candidate target = Line(Guid.NewGuid(), vendor, branch, 0, 100);
        Candidate[] candidates = [.. sizes.Select(size => Line(Guid.NewGuid(), vendor, branch, 1, size)), target];
        DiscountCartonVolumeCandidate scheme = Scheme([.. candidates.Select(item => item.Offer.ProductId)], 2m, null);
        var allowed = new HashSet<Guid> { target.Offer.ProductId };

        for (int order = 0; order < 2; order++)
        {
            CandidateTargetPlan plan = Assert.Single(GetCartDiscountSuggestionsQueryHandler.BuildCartonVolumeTargetPlans(
                [scheme], candidates, branch, allowed));
            Assert.Equal(displayedShare, plan.CurrentCartonShare);
            Assert.Equal(expectedPieces, plan.TargetQuantity);
            Array.Reverse(candidates);
        }
    }

    private static DiscountCartonVolumeCandidate Scheme(Guid[] products, decimal minimum, decimal? maximum) =>
        new(Guid.NewGuid(), "Carton volume", products, [new DiscountCartonVolumeTier(minimum, maximum, 0m, 10m)], true);

    private static Candidate Line(Guid product, Guid vendor, Guid branch, int quantity, int cartonSize, int packStep = 1)
    {
        DateTime pricedAt = new(2026, 9, 29, 4, 0, 0, DateTimeKind.Utc);
        var offer = new VerifiedQuote(Guid.NewGuid(), product, vendor, branch, Guid.NewGuid(), 1000, 900,
            "offer", "ref", "Vendor", "IRR", pricedAt, pricedAt, null, null, null, null);
        var facts = new CatalogDiscountFacts(product, "Product", "SKU", "piece", packStep, 0, packStep, cartonSize,
            0m, [], null, null);
        return new Candidate(Guid.NewGuid(), offer, facts, quantity, Math.Max(quantity, packStep), 1000);
    }

}
