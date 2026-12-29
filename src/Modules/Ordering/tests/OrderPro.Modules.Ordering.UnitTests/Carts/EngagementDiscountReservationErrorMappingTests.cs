using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Domain;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class EngagementDiscountReservationErrorMappingTests
{
    [Fact]
    public void Known_engagement_codes_are_preserved()
    {
        Error busy = EngagementDiscountReservationErrors.Map("Discounts.ReservationBusy");
        Assert.Equal("Discounts.ReservationBusy", busy.Code);
        Assert.Equal(ErrorType.Conflict, busy.Type);

        Error changed = EngagementDiscountReservationErrors.Map("DiscountReservations.SchemeChanged");
        Assert.Equal("DiscountReservations.SchemeChanged", changed.Code);
        Assert.Equal(ErrorType.Conflict, changed.Type);

        Error capacity = EngagementDiscountReservationErrors.Map("Discounts.CapacityExhausted");
        Assert.Equal("Discounts.CapacityExhausted", capacity.Code);
        Assert.Equal(ErrorType.Conflict, capacity.Type);
    }

    [Fact]
    public void Unknown_failures_keep_the_ordering_fallback()
    {
        Error mapped = EngagementDiscountReservationErrors.Map(null);
        Assert.Equal(OrderingErrors.DiscountReservationFailed, mapped);
    }
}
