using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class DiscountTests
{
    [Fact]
    public void ReplaceTiers_keeps_existing_rows_when_bounds_are_unchanged()
    {
        Discount discount = Volume();
        DiscountTier original = Tier(discount.Id, 1, 1, 1, 1, 2);
        Assert.True(discount.ReplaceTiers([original]).IsSuccess);
        Guid id = discount.Tiers.Single().Id;

        DiscountTier copy = Tier(discount.Id, 1, 1, 1, 1, 2);
        Assert.True(discount.ReplaceTiers([copy]).IsSuccess);

        DiscountTier kept = Assert.Single(discount.Tiers);
        Assert.Equal(id, kept.Id);
        Assert.Equal(2, kept.Value);
    }

    [Fact]
    public void ReplaceTiers_updates_in_place_when_count_stays_the_same()
    {
        Discount discount = Volume();
        DiscountTier original = Tier(discount.Id, 1, 1, 1, 1, 2);
        Assert.True(discount.ReplaceTiers([original]).IsSuccess);
        Guid id = discount.Tiers.Single().Id;

        DiscountTier changed = Tier(discount.Id, 1, 2, 1, 3, 5);
        Assert.True(discount.ReplaceTiers([changed]).IsSuccess);

        DiscountTier kept = Assert.Single(discount.Tiers);
        Assert.Equal(id, kept.Id);
        Assert.Equal(5, kept.Value);
        Assert.Equal(2, kept.MaxQuantity);
    }

    [Fact]
    public void SetImagePath_stores_trimmed_relative_key_and_clears_on_blank()
    {
        Discount discount = Volume();
        Assert.Null(discount.ImagePath);

        discount.SetImagePath("  discounts/sample.webp  ");
        Assert.Equal("discounts/sample.webp", discount.ImagePath);

        discount.SetImagePath("   ");
        Assert.Null(discount.ImagePath);

        discount.SetImagePath(null);
        Assert.Null(discount.ImagePath);
    }

    [Fact]
    public void Rehydrate_preserves_optional_image_path()
    {
        var discount = Discount.Rehydrate(
            Guid.Parse("22222222-2222-2222-2222-222222222222"),
            "name",
            "CODE",
            false,
            DiscountCategory.Cart,
            PromotionValueKind.Percent,
            5m,
            0m,
            0m,
            null,
            DiscountQuantityUnit.Piece,
            0,
            false,
            true,
            null,
            null,
            1,
            0,
            0,
            0,
            0,
            0,
            0,
            [],
            null,
            "discounts/card.webp");

        Assert.Equal("discounts/card.webp", discount.ImagePath);
    }

    private static Discount Volume()
    {
        Result<Discount> created = Discount.Create(
            "test v",
            "V140",
            DiscountCategory.Volume,
            PromotionValueKind.Percent,
            1,
            0,
            0,
            0,
            false,
            true,
            0,
            0,
            new DateTime(2026, 10, 17, 5, 56, 57, DateTimeKind.Utc),
            null,
            new DateTime(2026, 10, 17, 6, 0, 0, DateTimeKind.Utc));
        Assert.True(created.IsSuccess);
        return created.Value;
    }

    private static DiscountTier Tier(
        Guid discountId,
        int minQty,
        int maxQty,
        decimal minAmount,
        decimal maxAmount,
        decimal value)
    {
        _ = minAmount;
        _ = maxAmount;
        return VolumeTierFixtures.Reward(
            discountId,
            minQty,
            maxQty,
            value,
            1,
            VolumeCalculationBasis.Unit,
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1"));
    }
}
