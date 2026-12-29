using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class SharedAllocationParityTests
{
    [Fact]
    public void Shared_weight_split_matches_engagement_allocator_for_unequal_lines()
    {
        long[] weights = [100, 250, 50];
        Result<long[]> engine = DiscountAmountAllocator.Allocate(17, weights);
        Assert.True(engine.IsSuccess);
        Assert.True(CommercialMoney.TryAllocateByWeight(17, weights, out long[] shared));
        Assert.Equal(engine.Value, shared);
        Assert.Equal(17, shared.Sum());
    }

    [Fact]
    public void Engagement_keeps_equal_split_when_every_weight_is_zero()
    {
        Result<long[]> engine = DiscountAmountAllocator.Allocate(5, [0, 0, 0]);
        Assert.True(engine.IsSuccess);
        Assert.Equal(5, engine.Value.Sum());
        Assert.False(CommercialMoney.TryAllocateByWeight(5, [0, 0, 0], out _));
    }
}
