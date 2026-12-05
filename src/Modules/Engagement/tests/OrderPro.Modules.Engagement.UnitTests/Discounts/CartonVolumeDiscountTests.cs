using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class CartonVolumeDiscountTests
{
    private static readonly DateTime At = new(2026, 9, 29, 4, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("۰٫۱۲۵", 0.125)]
    [InlineData("0.125", 0.125)]
    [InlineData("  ", null)]
    public void Carton_input_preserves_decimal_value_and_blank_bound(string text, double? expected)
    {
        Assert.True(DiscountQuantityText.TryParse(text, true, out decimal? value));
        Assert.Equal(expected is null ? null : (decimal?)expected.Value, value);
    }

    [Theory]
    [InlineData("1/3", true)]
    [InlineData("0.3333333", true)]
    [InlineData("999999999999.999999", false)]
    [InlineData("1000000000000.00", true)]
    [InlineData("0.5", true)]
    [InlineData("1.00", false)]
    [InlineData("1.1", false)]
    public void Input_rejects_non_decimal_fraction_overflow_and_invalid_scale(string text, bool carton) =>
        Assert.False(DiscountQuantityText.TryParse(text, carton, out _));

    [Fact]
    public void Piece_bounds_require_integers_but_blank_is_unbounded()
    {
        Assert.True(DiscountQuantityText.TryParse("۵", false, out decimal? five));
        Assert.Equal(5m, five);
        Assert.True(DiscountQuantityText.TryParse("", false, out decimal? empty));
        Assert.Null(empty);
        Assert.False(DiscountQuantityText.TryParse("5.00", false, out _));
        Assert.False(DiscountQuantityText.TryParse("2147483648", false, out _));
        Assert.True(DiscountTierInputRules.IsValid("Piece", new DiscountTierInput("0", "5", 0, 0, 10)));
        Assert.False(DiscountTierInputRules.IsValid("Piece", new DiscountTierInput(null, null, 0, 0, 10)));
    }

    [Fact]
    public void Min_and_max_round_half_up_to_two_pieces()
    {
        Result<DiscountTier> created = DiscountTier.Create(Guid.NewGuid(), 0.125m, 0.125m, 0, 0, 10);
        Assert.True(created.IsSuccess);
        DiscountTier tier = created.Value;
        Assert.Equal(2, tier.FirstPiecesForMinimum(12));
        Assert.False(tier.QualifiesCarton(1, 12, 0));
        Assert.True(tier.QualifiesCarton(2, 12, 0));
        Assert.False(tier.QualifiesCarton(3, 12, 0));
    }

    [Theory]
    [InlineData(0.20, 12, 2)]
    [InlineData(0.33, 12, 4)]
    [InlineData(0.125, 12, 2)]
    [InlineData(0.20, 24, 5)]
    public void Carton_minimum_and_maximum_are_inclusive_after_half_up_conversion(
        double bound, int piecesPerCarton, int expectedPieces)
    {
        Result<DiscountTier> created = DiscountTier.Create(Guid.NewGuid(), (decimal)bound, (decimal)bound, 0, 0, 10);
        Assert.True(created.IsSuccess);
        DiscountTier tier = created.Value;
        Assert.Equal(expectedPieces, tier.FirstPiecesForMinimum(piecesPerCarton));
        Assert.False(tier.QualifiesCarton(expectedPieces - 1, piecesPerCarton, 0));
        Assert.True(tier.QualifiesCarton(expectedPieces, piecesPerCarton, 0));
        Assert.False(tier.QualifiesCarton(expectedPieces + 1, piecesPerCarton, 0));
    }

    [Fact]
    public void Two_products_keep_their_own_tiers_and_split_allocations_across_lines()
    {
        Discount discount = CartonScheme();
        Result<DiscountTier> low = DiscountTier.Create(discount.Id, 0.20m, 0.32m, 0, 0, 10);
        Result<DiscountTier> high = DiscountTier.Create(discount.Id, 0.33m, null, 0, 0, 20);
        Assert.True(low.IsSuccess);
        Assert.True(high.IsSuccess);
        Assert.True(discount.ReplaceTiers([low.Value, high.Value]).IsSuccess);

        var firstProduct = Guid.NewGuid();
        var secondProduct = Guid.NewGuid();
        DiscountLine first = new(Guid.NewGuid(), firstProduct, null, 1, 10_000, 12, new HashSet<Guid>());
        DiscountLine second = new(Guid.NewGuid(), firstProduct, null, 1, 10_000, 12, new HashSet<Guid>());
        DiscountLine third = new(Guid.NewGuid(), secondProduct, null, 8, 10_000, 24, new HashSet<Guid>());

        DiscountEvaluation result = EvaluateDetailed(discount, [first, second, third]);
        Assert.Equal(18_000, result.DiscountMinorUnits);
        IReadOnlyList<DiscountAllocation> allocations = Assert.Single(result.Applied).Allocations;
        Assert.Equal(1_000, Assert.Single(allocations, x => x.ItemId == first.ItemId).AmountMinorUnits);
        Assert.Equal(1_000, Assert.Single(allocations, x => x.ItemId == second.ItemId).AmountMinorUnits);
        Assert.Equal(16_000, Assert.Single(allocations, x => x.ItemId == third.ItemId).AmountMinorUnits);
    }

    [Fact]
    public void Carton_tier_does_not_apply_when_packaging_is_unknown()
    {
        Discount discount = CartonScheme();
        Result<DiscountTier> tier = DiscountTier.Create(discount.Id, 0.20m, null, 0, 0, 10);
        Assert.True(tier.IsSuccess);
        Assert.True(discount.ReplaceTiers([tier.Value]).IsSuccess);
        Assert.False(tier.Value.QualifiesCarton(100, 0, 0));
        Assert.Null(VolumeQuantityPolicy.SelectTierFor(discount, discount.Tiers, 100, 0, 1_000_000));
        Assert.Null(tier.Value.FirstPiecesForMinimum(0));

        DiscountLine line = new(Guid.NewGuid(), Guid.NewGuid(), null, 100, 10_000, 0, new HashSet<Guid>());
        Assert.Equal(0, EvaluateDetailed(discount, [line]).DiscountMinorUnits);
    }

    [Fact]
    public void A_carton_tier_uses_each_products_actual_pack_size()
    {
        Discount discount = CartonScheme();
        Result<DiscountTier> tier = DiscountTier.Create(discount.Id, 0.20m, null, 0, 0, 10);
        Assert.True(tier.IsSuccess);
        Assert.True(discount.ReplaceTiers([tier.Value]).IsSuccess);

        DiscountLine smallPack = new(Guid.NewGuid(), Guid.NewGuid(), null, 2, 10_000, 12, new HashSet<Guid>());
        DiscountLine largePack = new(Guid.NewGuid(), Guid.NewGuid(), null, 2, 10_000, 24, new HashSet<Guid>());
        Assert.Equal(2_000, EvaluateDetailed(discount, [smallPack, largePack]).DiscountMinorUnits);
        Assert.Equal(5, tier.Value.FirstPiecesForMinimum(24));
    }

    [Fact]
    public void Engine_progress_and_selection_use_the_same_rounded_bounds()
    {
        Discount discount = CartonScheme();
        Result<DiscountTier> created = DiscountTier.Create(discount.Id, 0.125m, 0.125m, 0, 0, 10);
        Assert.True(created.IsSuccess);
        Assert.True(discount.ReplaceTiers([created.Value]).IsSuccess);

        Assert.Null(VolumeQuantityPolicy.SelectTierFor(discount, discount.Tiers, 1, 12, 10_000));
        Assert.Same(created.Value, VolumeQuantityPolicy.SelectTierFor(discount, discount.Tiers, 2, 12, 20_000));
        Assert.Null(VolumeQuantityPolicy.SelectTierFor(discount, discount.Tiers, 3, 12, 30_000));
        Assert.Equal(false, LadderProgressPolicy.Calculate(discount, [.. discount.Tiers], 1, 12)?.IsActive);
        Assert.Equal(true, LadderProgressPolicy.Calculate(discount, [.. discount.Tiers], 2, 12)?.IsActive);
        Assert.Equal(false, LadderProgressPolicy.Calculate(discount, [.. discount.Tiers], 3, 12)?.IsActive);
        Assert.Equal(0, Evaluate(discount, 1));
        Assert.Equal(2_000, Evaluate(discount, 2));
        Assert.Equal(0, Evaluate(discount, 3));
    }

    [Fact]
    public void Tier_rejects_reversed_and_unbounded_empty_bounds()
    {
        Assert.True(DiscountTier.Create(Guid.NewGuid(), 0.50m, 0.25m, 0, 0, 10).IsFailure);
        Assert.True(DiscountTier.Create(Guid.NewGuid(), null, null, 0, 0, 10).IsFailure);
        Assert.True(DiscountTier.Create(Guid.NewGuid(), 0.25m, null, 0, 0, 10).IsSuccess);
    }

    private static Discount CartonScheme()
    {
        Result<Discount> created = Discount.Create("carton-volume", "CARTONVOL", DiscountCategory.Volume,
            PromotionValueKind.Percent, 50m, 0, 0, 0, false, false, 1, 0, null, null, At);
        Assert.True(created.IsSuccess);
        created.Value.ConfigureMethodAndUnit(null, DiscountQuantityUnit.Carton);
        return created.Value;
    }

    private static long Evaluate(Discount discount, int quantity)
    {
        DiscountLine line = new(Guid.NewGuid(), Guid.NewGuid(), null, quantity, 10_000, 12, new HashSet<Guid>());
        return EvaluateDetailed(discount, [line]).DiscountMinorUnits;
    }

    private static DiscountEvaluation EvaluateDetailed(Discount discount, IReadOnlyList<DiscountLine> lines)
    {
        DiscountCandidate candidate = new(discount, new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>(),
            new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>(), [.. discount.Tiers]);
        DiscountAudience audience = new(null, new HashSet<Guid>(), new HashSet<Guid>(), null, []);
        Result<DiscountEvaluation> result = DiscountEngine.Evaluate(lines, audience, [candidate], At);
        Assert.True(result.IsSuccess);
        return result.Value;
    }
}
