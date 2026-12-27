using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class VolumeCombinationSuggestionTests
{
    [Fact]
    public void Carton_tier_completes_with_two_products_when_neither_can_finish_alone()
    {
        var vendor = Guid.NewGuid();
        var branch = Guid.NewGuid();
        Candidate oil = Line(Guid.NewGuid(), vendor, branch, quantity: 12, cartonSize: 12, maxOrder: 24, unitPrice: 40_000_000);
        Candidate paste = Line(Guid.NewGuid(), vendor, branch, quantity: 0, cartonSize: 24, maxOrder: 24, unitPrice: 2_000_000);
        Guid[] products = [oil.Offer.ProductId, paste.Offer.ProductId];
        DiscountCartonVolumeCandidate scheme = new(
            Guid.NewGuid(),
            "Carton mix",
            products,
            [new DiscountCartonVolumeTier(3m, null, 0m, 5m, products, "Carton", 1, "Percent")]);

        Assert.Empty(IndependentVolumeSuggestionPlanner.Build([scheme], [oil, paste], branch, null));

        ComboTargetPlan plan = Assert.Single(IndependentVolumeSuggestionPlanner.BuildCombinations(
            [scheme], [oil, paste], branch, null));
        Assert.Equal(scheme.DiscountId, plan.DiscountId);
        Assert.Equal(2, plan.Targets.Count);
        Assert.Contains(plan.Targets, target => target.Candidate.ItemId == oil.ItemId && target.TargetQuantity == 24);
        Assert.Contains(plan.Targets, target => target.Candidate.ItemId == paste.ItemId && target.TargetQuantity == 24);
    }

    [Fact]
    public void Carton_tier_completes_with_three_products_when_pairs_are_short()
    {
        var vendor = Guid.NewGuid();
        var branch = Guid.NewGuid();
        Candidate first = Line(Guid.NewGuid(), vendor, branch, quantity: 0, cartonSize: 12, maxOrder: 6, unitPrice: 1_000);
        Candidate second = Line(Guid.NewGuid(), vendor, branch, quantity: 0, cartonSize: 24, maxOrder: 6, unitPrice: 1_000);
        Candidate third = Line(Guid.NewGuid(), vendor, branch, quantity: 0, cartonSize: 16, maxOrder: 4, unitPrice: 1_000);
        Guid[] products = [first.Offer.ProductId, second.Offer.ProductId, third.Offer.ProductId];
        DiscountCartonVolumeCandidate scheme = new(
            Guid.NewGuid(),
            "Carton mix",
            products,
            [new DiscountCartonVolumeTier(1m, null, 0m, 5m, products, "Carton", 1, "Percent")]);

        ComboTargetPlan[] plans = IndependentVolumeSuggestionPlanner.BuildCombinations(
            [scheme], [first, second, third], branch, null);
        Assert.Contains(plans, plan => plan.Targets.Count == 3);
    }

    [Fact]
    public void Combination_pool_keeps_a_later_product_when_unit_price_is_not_the_best_carton_cost()
    {
        var vendor = Guid.NewGuid();
        var branch = Guid.NewGuid();
        Candidate[] cheapSmall =
        [
            .. Enumerable.Range(0, 6).Select(_ =>
                Line(Guid.NewGuid(), vendor, branch, quantity: 0, cartonSize: 48, maxOrder: 2, unitPrice: 100))
        ];
        Candidate useful = Line(Guid.NewGuid(), vendor, branch, quantity: 0, cartonSize: 12, maxOrder: 6, unitPrice: 800);
        Candidate partner = Line(Guid.NewGuid(), vendor, branch, quantity: 0, cartonSize: 12, maxOrder: 6, unitPrice: 900);
        Candidate[] candidates = [.. cheapSmall, useful, partner];
        Guid[] products = [.. candidates.Select(item => item.Offer.ProductId)];
        DiscountCartonVolumeCandidate scheme = new(
            Guid.NewGuid(),
            "Carton mix",
            products,
            [new DiscountCartonVolumeTier(1m, null, 0m, 5m, products, "Carton", 1, "Percent")]);

        ComboTargetPlan[] plans = IndependentVolumeSuggestionPlanner.BuildCombinations(
            [scheme], candidates, branch, null);
        Assert.Contains(
            plans,
            plan => plan.Targets.Any(target => target.Candidate.Offer.ProductId == useful.Offer.ProductId)
                && plan.Targets.Any(target => target.Candidate.Offer.ProductId == partner.Offer.ProductId));
    }

    [Fact]
    public void Combination_search_stays_inside_the_tier_products()
    {
        var vendor = Guid.NewGuid();
        var branch = Guid.NewGuid();
        Candidate oil = Line(Guid.NewGuid(), vendor, branch, quantity: 12, cartonSize: 12, maxOrder: 24, unitPrice: 1_000);
        Candidate outsider = Line(Guid.NewGuid(), vendor, branch, quantity: 0, cartonSize: 12, maxOrder: 48, unitPrice: 1_000);
        Guid[] products = [oil.Offer.ProductId];
        DiscountCartonVolumeCandidate scheme = new(
            Guid.NewGuid(),
            "Carton mix",
            products,
            [new DiscountCartonVolumeTier(3m, null, 0m, 5m, products, "Carton", 1, "Percent")]);

        Assert.Empty(IndependentVolumeSuggestionPlanner.BuildCombinations(
            [scheme], [oil, outsider], branch, null));
    }

    private static Candidate Line(
        Guid product,
        Guid vendor,
        Guid branch,
        int quantity,
        int cartonSize,
        int maxOrder,
        long unitPrice)
    {
        DateTime pricedAt = new(2026, 9, 29, 4, 0, 0, DateTimeKind.Utc);
        var offer = new VerifiedQuote(
            Guid.NewGuid(), product, vendor, branch, Guid.NewGuid(), unitPrice, unitPrice,
            "offer", "ref", "Vendor", "IRR", pricedAt, pricedAt, null, null, null, null);
        var facts = new CatalogDiscountFacts(
            product, "Product", "SKU", "piece", 1, maxOrder, 1, cartonSize, 0m, [], null, null);
        return new Candidate(Guid.NewGuid(), offer, facts, quantity, Math.Max(quantity, 1), unitPrice);
    }
}
