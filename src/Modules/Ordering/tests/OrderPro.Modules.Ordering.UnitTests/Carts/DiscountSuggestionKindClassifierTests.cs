using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class DiscountSuggestionKindClassifierTests
{
    [Fact]
    public void Existing_line_better_tier_percent_is_next_tier()
    {
        DiscountSuggestionKindClassifier.LineState[] lines =
        [
            new(
                Guid.NewGuid(),
                IsExisting: true,
                TaxPercent: 10m,
                BaselineTierPercent: 10m,
                BaselineTierFixedMinorUnits: null,
                TargetTierPercent: 20m,
                TargetTierFixedMinorUnits: null,
                BaselineDiscountMinorUnits: 100,
                TargetDiscountMinorUnits: 250)
        ];

        Assert.Equal(
            CartDiscountSuggestionKinds.NextTier,
            DiscountSuggestionKindClassifier.Classify(lines));
    }

    [Fact]
    public void Same_tier_more_units_is_not_next_tier()
    {
        DiscountSuggestionKindClassifier.LineState[] lines =
        [
            new(
                Guid.NewGuid(),
                IsExisting: true,
                TaxPercent: 10m,
                BaselineTierPercent: 20m,
                BaselineTierFixedMinorUnits: null,
                TargetTierPercent: 20m,
                TargetTierFixedMinorUnits: null,
                BaselineDiscountMinorUnits: 100,
                TargetDiscountMinorUnits: 200)
        ];

        Assert.Equal(
            CartDiscountSuggestionKinds.IndependentDiscount,
            DiscountSuggestionKindClassifier.Classify(lines));
    }

    [Fact]
    public void Only_new_line_discount_is_independent()
    {
        var existingId = Guid.NewGuid();
        var newId = Guid.NewGuid();
        DiscountSuggestionKindClassifier.LineState[] lines =
        [
            new(
                existingId,
                IsExisting: true,
                TaxPercent: 10m,
                BaselineTierPercent: 10m,
                BaselineTierFixedMinorUnits: null,
                TargetTierPercent: 10m,
                TargetTierFixedMinorUnits: null,
                BaselineDiscountMinorUnits: 50,
                TargetDiscountMinorUnits: 50),
            new(
                newId,
                IsExisting: false,
                TaxPercent: 10m,
                BaselineTierPercent: null,
                BaselineTierFixedMinorUnits: null,
                TargetTierPercent: 50m,
                TargetTierFixedMinorUnits: null,
                BaselineDiscountMinorUnits: 0,
                TargetDiscountMinorUnits: 1_000_000)
        ];

        Assert.Equal(
            CartDiscountSuggestionKinds.IndependentDiscount,
            DiscountSuggestionKindClassifier.Classify(lines));
    }

    [Fact]
    public void New_line_that_also_improves_existing_is_next_tier()
    {
        DiscountSuggestionKindClassifier.LineState[] lines =
        [
            new(
                Guid.NewGuid(),
                IsExisting: true,
                TaxPercent: 10m,
                BaselineTierPercent: 10m,
                BaselineTierFixedMinorUnits: null,
                TargetTierPercent: 30m,
                TargetTierFixedMinorUnits: null,
                BaselineDiscountMinorUnits: 100,
                TargetDiscountMinorUnits: 400),
            new(
                Guid.NewGuid(),
                IsExisting: false,
                TaxPercent: 10m,
                BaselineTierPercent: null,
                BaselineTierFixedMinorUnits: null,
                TargetTierPercent: 30m,
                TargetTierFixedMinorUnits: null,
                BaselineDiscountMinorUnits: 0,
                TargetDiscountMinorUnits: 200)
        ];

        Assert.Equal(
            CartDiscountSuggestionKinds.NextTier,
            DiscountSuggestionKindClassifier.Classify(lines));
    }
}
