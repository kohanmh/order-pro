using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class VolumeSchemeReadyTests
{
    [Fact]
    public void Active_volume_scheme_requires_at_least_one_tier_with_products()
    {
        Discount discount = VolumeScheme();
        Assert.True(discount.SetActive(true).IsFailure);

        DiscountTier tier = VolumeTierFixtures.Percent(
            discount.Id,
            12,
            null,
            2,
            1,
            VolumeCalculationBasis.Unit,
            Guid.NewGuid());
        Assert.True(discount.ReplaceTiers([tier]).IsSuccess);
        Assert.True(discount.SetActive(true).IsSuccess);
        Assert.True(discount.EnsureVolumeSchemeReady().IsSuccess);
    }

    [Fact]
    public void Invalid_carton_packaging_does_not_fall_back_to_a_lower_tier()
    {
        Discount discount = VolumeScheme();
        var product = Guid.NewGuid();
        DiscountTier first = VolumeTierFixtures.Percent(
            discount.Id, 1, null, 2, 1, VolumeCalculationBasis.Unit, product);
        DiscountTier second = VolumeTierFixtures.Percent(
            discount.Id, 1, null, 5, 2, VolumeCalculationBasis.Carton, product);
        Assert.True(discount.ReplaceTiers([first, second]).IsSuccess);

        var candidate = new DiscountCandidate(
            discount,
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            discount.Tiers.ToArray());
        DiscountLine line = new(Guid.NewGuid(), product, null, 12, 10_000, 0, new HashSet<Guid>());
        DiscountEvaluation evaluation = DiscountEngine.Evaluate(
            [line],
            new DiscountAudience(null, new HashSet<Guid>(), new HashSet<Guid>(), null, []),
            [candidate],
            new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc)).Value;

        Assert.Equal(0, evaluation.DiscountMinorUnits);
    }

    private static Discount VolumeScheme()
    {
        Discount created = Discount.Create(
            "حجمی",
            "VOL-READY",
            DiscountCategory.Volume,
            PromotionValueKind.Percent,
            0,
            0,
            0,
            0,
            false,
            false,
            1,
            0,
            null,
            null,
            DateTime.UtcNow).Value;
        Assert.True(created.SetActive(false).IsSuccess);
        return created;
    }
}
