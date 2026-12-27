using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class ScalarVolumeSuggestionMathTests
{
    [Fact]
    public void Piece_volume_uses_other_eligible_lines_and_keeps_later_tiers()
    {
        var vendor = Guid.NewGuid();
        var branch = Guid.NewGuid();
        Candidate first = Line(Guid.NewGuid(), vendor, branch, quantity: 6, unitPrice: 1000);
        Candidate second = Line(Guid.NewGuid(), vendor, branch, quantity: 4, unitPrice: 1000);
        Guid[] products = [first.Offer.ProductId, second.Offer.ProductId];
        DiscountCartonVolumeCandidate scheme = new(
            Guid.NewGuid(),
            "Piece volume",
            products,
            [
                new DiscountCartonVolumeTier(12, 23, 0, 3, products, "Unit", 1, "Percent"),
                new DiscountCartonVolumeTier(24, null, 0, 7, products, "Unit", 2, "Percent")
            ]);

        CandidateTargetPlan[] plans = IndependentVolumeSuggestionPlanner.Build(
            [scheme], [first, second], branch, null);

        Assert.Contains(plans, plan => plan.Candidate.ItemId == first.ItemId && plan.TargetQuantity == 8);
        Assert.Contains(plans, plan => plan.Candidate.ItemId == first.ItemId && plan.TargetQuantity == 20);
        Assert.DoesNotContain(plans, plan => plan.TargetQuantity == 12 && plan.Candidate.ItemId == first.ItemId);
    }

    [Fact]
    public void Piece_volume_ignores_blocked_progress_because_only_eligible_candidates_are_passed()
    {
        var vendor = Guid.NewGuid();
        var branch = Guid.NewGuid();
        Candidate eligible = Line(Guid.NewGuid(), vendor, branch, quantity: 10, unitPrice: 1000);
        Guid[] products = [eligible.Offer.ProductId];
        DiscountCartonVolumeCandidate scheme = new(
            Guid.NewGuid(),
            "Piece volume",
            products,
            [new DiscountCartonVolumeTier(12, null, 0, 5, products, "Unit", 1, "Percent")]);

        CandidateTargetPlan plan = Assert.Single(IndependentVolumeSuggestionPlanner.Build(
            [scheme], [eligible], branch, null));
        Assert.Equal(12, plan.TargetQuantity);
    }

    [Fact]
    public void Rial_volume_uses_eligible_line_amount_only()
    {
        var vendor = Guid.NewGuid();
        var branch = Guid.NewGuid();
        Candidate eligible = Line(Guid.NewGuid(), vendor, branch, quantity: 5, unitPrice: 100_000);
        Guid[] products = [eligible.Offer.ProductId];
        DiscountCartonVolumeCandidate scheme = new(
            Guid.NewGuid(),
            "Rial volume",
            products,
            [new DiscountCartonVolumeTier(1_000_000, null, 0, 4, products, "Amount", 1, "Percent")]);

        CandidateTargetPlan plan = Assert.Single(IndependentVolumeSuggestionPlanner.Build(
            [scheme], [eligible], branch, null));
        Assert.Equal(10, plan.TargetQuantity);
    }

    [Fact]
    public void Optional_combo_product_can_be_skipped_when_another_allowed_product_completes_the_scheme()
    {
        var vendor = Guid.NewGuid();
        var branch = Guid.NewGuid();
        Candidate required = Line(Guid.NewGuid(), vendor, branch, quantity: 1, unitPrice: 1000);
        Candidate optional = Line(Guid.NewGuid(), vendor, branch, quantity: 0, unitPrice: 1000);
        var combo = new DiscountComboCandidate(
            Guid.NewGuid(),
            "Optional combo",
            [
                new DiscountComboProductRequirement(required.Offer.ProductId, 2, IsRequired: true),
                new DiscountComboProductRequirement(optional.Offer.ProductId, 1, IsRequired: false)
            ]);

        ComboTargetPlan plan = Assert.Single(SuggestionTargetCalculator.BuildComboTargetPlans(
            [combo], [required], branch, null));
        Assert.Equal(required.ItemId, Assert.Single(plan.Targets).Candidate.ItemId);
        Assert.Equal(2, plan.Targets[0].TargetQuantity);
    }

    [Fact]
    public void Required_combo_product_missing_from_eligible_candidates_rejects_the_plan()
    {
        var vendor = Guid.NewGuid();
        var branch = Guid.NewGuid();
        Candidate required = Line(Guid.NewGuid(), vendor, branch, quantity: 1, unitPrice: 1000);
        var missing = Guid.NewGuid();
        var combo = new DiscountComboCandidate(
            Guid.NewGuid(),
            "Required combo",
            [
                new DiscountComboProductRequirement(required.Offer.ProductId, 2),
                new DiscountComboProductRequirement(missing, 1)
            ]);

        Assert.Empty(SuggestionTargetCalculator.BuildComboTargetPlans([combo], [required], branch, null));
    }

    private static Candidate Line(Guid product, Guid vendor, Guid branch, int quantity, long unitPrice)
    {
        DateTime pricedAt = new(2026, 9, 29, 4, 0, 0, DateTimeKind.Utc);
        var offer = new VerifiedQuote(
            Guid.NewGuid(), product, vendor, branch, Guid.NewGuid(), unitPrice, unitPrice - 100,
            "offer", "ref", "Vendor", "IRR", pricedAt, pricedAt, null, null, null, null);
        var facts = new CatalogDiscountFacts(product, "Product", "SKU", "piece", 1, 1000, 1, 1, 0m, [], null, null);
        return new Candidate(Guid.NewGuid(), offer, facts, quantity, Math.Max(quantity, 1), unitPrice);
    }
}
