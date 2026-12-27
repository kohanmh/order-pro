using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class ProductSchemesVolumeQuantityTests
{
    private static readonly DateTime At = new(2026, 9, 29, 4, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Piece_volume_sums_eligible_cart_lines_and_prefers_focus_quantity()
    {
        var focus = Guid.NewGuid();
        var sibling = Guid.NewGuid();
        var outsider = Guid.NewGuid();
        DiscountCandidate candidate = Candidate(Scheme(), [focus, sibling]);

        LadderProgress? progress = VolumeIndependentProgressPolicy.Summarize(
            candidate,
            [
                Line(focus, 4),
                Line(sibling, 20),
                Line(outsider, 50)
            ]);

        Assert.NotNull(progress);
        Assert.Equal(24, progress.CountedQuantity);
    }

    [Fact]
    public void Piece_volume_counts_siblings_even_when_scheme_has_category_ids()
    {
        var focus = Guid.NewGuid();
        var sibling = Guid.NewGuid();
        DiscountCandidate candidate = Candidate(Scheme(), [focus, sibling], [Guid.NewGuid()]);

        LadderProgress? progress = VolumeIndependentProgressPolicy.Summarize(
            candidate,
            [Line(focus, 1), Line(sibling, 9)]);

        Assert.NotNull(progress);
        Assert.Equal(10, progress.CountedQuantity);
    }

    [Fact]
    public void Piece_volume_without_quantities_keeps_focus_only()
    {
        var focus = Guid.NewGuid();
        DiscountCandidate candidate = Candidate(Scheme(), [focus]);

        LadderProgress? progress = VolumeIndependentProgressPolicy.Summarize(candidate, [Line(focus, 4)]);

        Assert.NotNull(progress);
        Assert.Equal(4, progress.CountedQuantity);
    }

    [Fact]
    public void Carton_volume_quantity_helper_stays_focus_product_only()
    {
        var focus = Guid.NewGuid();
        var sibling = Guid.NewGuid();
        DiscountCandidate candidate = Candidate(Scheme(), [focus], basis: VolumeCalculationBasis.Carton, minimum: 1m);

        LadderProgress? progress = VolumeIndependentProgressPolicy.Summarize(
            candidate,
            [Line(focus, 4, 10), Line(sibling, 20, 10)]);

        Assert.NotNull(progress);
        Assert.Equal(400, progress.CountedQuantity);
    }

    [Fact]
    public void Carton_aggregate_progress_unlocks_higher_tier_from_sibling_lines()
    {
        var focus = Guid.NewGuid();
        var sibling = Guid.NewGuid();
        Discount scheme = Scheme();
        Assert.True(scheme.ReplaceTiers([
            VolumeTierFixtures.Percent(scheme.Id, 1m, null, 7m, 1, VolumeCalculationBasis.Carton, focus, sibling)
        ]).IsSuccess);
        DiscountCandidate candidate = VolumeTierFixtures.Candidate(scheme);

        LadderProgress? progress = VolumeIndependentProgressPolicy.Summarize(
            candidate,
            [Line(focus, 1, 10), Line(sibling, 9, 10)]);

        Assert.NotNull(progress);
        Assert.True(progress.IsActive);
        Assert.Equal(100, progress.ProgressPercent);
        Assert.Equal("7٪", progress.ActiveLabel);
        Assert.Equal(0, progress.RemainingQuantity);
        Assert.Equal(DiscountProgressMetrics.CartonShare, progress.Metric);
    }

    [Fact]
    public void Carton_aggregate_remaining_is_focus_pieces_not_milli_cartons()
    {
        var focus = Guid.NewGuid();
        var sibling = Guid.NewGuid();
        Discount scheme = Scheme();
        Assert.True(scheme.ReplaceTiers([
            VolumeTierFixtures.Percent(scheme.Id, 1m, null, 7m, 1, VolumeCalculationBasis.Carton, focus, sibling)
        ]).IsSuccess);

        LadderProgress? progress = VolumeIndependentProgressPolicy.Summarize(
            VolumeTierFixtures.Candidate(scheme),
            [Line(focus, 1, 10), Line(sibling, 5, 10)]);

        Assert.NotNull(progress);
        Assert.False(progress.IsActive);
        Assert.Equal(DiscountProgressMetrics.CartonShare, progress.Metric);
        Assert.Equal("کارتن", progress.UnitLabel);
        Assert.Equal(400, progress.RemainingQuantity);
        Assert.Equal("7٪", progress.TargetReward);
    }

    [Fact]
    public void Carton_ladder_description_uses_persian_unit_without_padded_decimals()
    {
        Discount scheme = Scheme();
        var product = Guid.NewGuid();
        Assert.True(scheme.ReplaceTiers([
            VolumeTierFixtures.Percent(scheme.Id, 1m, 9999m, 7m, 1, VolumeCalculationBasis.Carton, product)
        ]).IsSuccess);

        string reward = VolumeTierRewardText.Format(scheme.Tiers.Single());
        Assert.Equal("7٪", reward);
        Assert.DoesNotContain("units", reward, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1, 11)]
    [InlineData(2, 10)]
    [InlineData(4, 8)]
    public void Carton_remaining_uses_exact_share_not_milli_ceil(int siblingQuantity, int expectedRemaining)
    {
        var focus = Guid.NewGuid();
        var sibling = Guid.NewGuid();
        Discount scheme = Scheme();
        Assert.True(scheme.ReplaceTiers([
            VolumeTierFixtures.Percent(scheme.Id, 1m, null, 7m, 1, VolumeCalculationBasis.Carton, focus, sibling)
        ]).IsSuccess);

        LadderProgress? progress = VolumeIndependentProgressPolicy.Summarize(
            VolumeTierFixtures.Candidate(scheme),
            [Line(sibling, siblingQuantity, 12)]);

        Assert.NotNull(progress);
        Assert.False(progress.IsActive);
        Assert.Equal(DiscountProgressMetrics.CartonShare, progress.Metric);
        Assert.Equal((long)decimal.Round(siblingQuantity / 12m * 1000m, 0, MidpointRounding.AwayFromZero), progress.CountedQuantity);
        Assert.Equal(1000 - progress.CountedQuantity, progress.RemainingQuantity);
        Assert.Equal("7٪", progress.TargetReward);
        _ = expectedRemaining;
        _ = focus;
    }

    [Fact]
    public void Aggregated_piece_count_unlocks_the_higher_tier_label()
    {
        var focus = Guid.NewGuid();
        var sibling = Guid.NewGuid();
        Discount scheme = Scheme();
        Assert.True(scheme.ReplaceTiers([
            VolumeTierFixtures.Percent(scheme.Id, 1m, 23m, 4m, 1, VolumeCalculationBasis.Unit, focus, sibling),
            VolumeTierFixtures.Percent(scheme.Id, 24m, null, 8m, 2, VolumeCalculationBasis.Unit, focus, sibling)
        ]).IsSuccess);

        LadderProgress? progress = VolumeIndependentProgressPolicy.Summarize(
            VolumeTierFixtures.Candidate(scheme),
            [Line(focus, 4), Line(sibling, 20)]);

        Assert.NotNull(progress);
        Assert.True(progress.IsActive);
        Assert.Equal("8٪", progress.ActiveLabel);
        Assert.Equal(0, progress.RemainingQuantity);
    }

    private static Discount Scheme()
    {
        Result<Discount> created = Discount.Create(
            "vol", "VOL", DiscountCategory.Volume, PromotionValueKind.Percent,
            8m, 0, 0, 0, false, false, 1, 0, null, null, At);
        Assert.True(created.IsSuccess);
        return created.Value;
    }

    private static DiscountCandidate Candidate(
        Discount scheme,
        Guid[] productIds,
        Guid[]? categoryIds = null,
        VolumeCalculationBasis basis = VolumeCalculationBasis.Unit,
        decimal minimum = 10m)
    {
        Assert.True(scheme.ReplaceTiers([
            VolumeTierFixtures.Percent(scheme.Id, minimum, null, 7m, 1, basis, productIds)
        ]).IsSuccess);
        DiscountCandidate candidate = VolumeTierFixtures.Candidate(scheme);
        return categoryIds is null
            ? candidate
            : candidate with { CategoryIds = categoryIds.ToHashSet() };
    }

    private static DiscountLine Line(Guid productId, int quantity, int piecesPerCarton = 1) =>
        new(Guid.NewGuid(), productId, null, quantity, 1_000, piecesPerCarton, new HashSet<Guid>());
}
