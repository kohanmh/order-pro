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
