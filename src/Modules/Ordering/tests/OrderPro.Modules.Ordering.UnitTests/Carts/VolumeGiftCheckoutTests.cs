using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Carts.Commands.CheckoutCart;
using OrderPro.Modules.Ordering.Domain.Carts.CartVolumeGiftChoices;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class VolumeGiftCheckoutTests
{
    [Fact]
    public void One_missing_item_disables_the_whole_option()
    {
        Assert.Equal(
            VolumeGiftOptionAvailability.Unavailable,
            VolumeGiftCheckout.Classify(inventoryFailed: false, offerMissing: true, stockShort: false));
    }

    [Fact]
    public void Inventory_failure_is_not_unavailability()
    {
        Assert.Equal(
            VolumeGiftOptionAvailability.InventoryError,
            VolumeGiftCheckout.Classify(inventoryFailed: true, offerMissing: true, stockShort: true));
    }

    [Fact]
    public void All_options_unavailable_stays_on_the_tier_and_requires_waiver()
    {
        CheckoutVolumeReward reward = GiftReward();
        VolumeGiftCheckoutAction action = VolumeGiftCheckout.Decide(
            reward,
            choice: null,
            new Dictionary<Guid, VolumeGiftOptionAvailability>
            {
                [OptionA] = VolumeGiftOptionAvailability.Unavailable,
                [OptionB] = VolumeGiftOptionAvailability.Unavailable
            });

        Assert.Equal(VolumeGiftCheckoutAction.RequireWaiver, action);
    }

    [Fact]
    public void Explicit_waiver_is_accepted_only_when_nothing_is_selectable()
    {
        CartVolumeGiftChoice choice = CartVolumeGiftChoice.Create(
            Guid.NewGuid(), Guid.NewGuid(), DiscountId, TierId, null, waived: true, DateTime.UtcNow).Value;
        VolumeGiftCheckoutAction action = VolumeGiftCheckout.Decide(
            GiftReward(),
            choice,
            new Dictionary<Guid, VolumeGiftOptionAvailability>
            {
                [OptionA] = VolumeGiftOptionAvailability.Unavailable,
                [OptionB] = VolumeGiftOptionAvailability.Unavailable
            });

        Assert.Equal(VolumeGiftCheckoutAction.ConfirmWaiver, action);
    }

    [Fact]
    public void Selected_option_is_confirmed_and_a_later_stock_loss_is_rejected()
    {
        CartVolumeGiftChoice choice = CartVolumeGiftChoice.Create(
            Guid.NewGuid(), Guid.NewGuid(), DiscountId, TierId, OptionA, waived: false, DateTime.UtcNow).Value;
        Assert.Equal(
            VolumeGiftCheckoutAction.ConfirmGift,
            VolumeGiftCheckout.Decide(GiftReward(), choice, BothAvailable()));
        Assert.Equal(
            VolumeGiftCheckoutAction.SelectionStale,
            VolumeGiftCheckout.Decide(
                GiftReward(),
                choice,
                new Dictionary<Guid, VolumeGiftOptionAvailability>
                {
                    [OptionA] = VolumeGiftOptionAvailability.Unavailable,
                    [OptionB] = VolumeGiftOptionAvailability.Available
                }));
    }

    [Fact]
    public void Choice_for_a_different_tier_does_not_apply()
    {
        CartVolumeGiftChoice choice = CartVolumeGiftChoice.Create(
            Guid.NewGuid(), Guid.NewGuid(), DiscountId, Guid.NewGuid(), OptionA, waived: false, DateTime.UtcNow).Value;
        Assert.Equal(
            VolumeGiftCheckoutAction.RequireSelection,
            VolumeGiftCheckout.Decide(GiftReward(), choice, BothAvailable()));
    }

    [Fact]
    public void Shared_stock_demand_adds_the_purchased_quantity()
    {
        Assert.Equal(8, VolumeGiftCheckout.Demand([], Guid.NewGuid(), 8));
    }

    private static readonly Guid DiscountId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TierId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid OptionA = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid OptionB = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

    private static CheckoutVolumeReward GiftReward() => new(
        DiscountId,
        null,
        TierId,
        "Carton",
        "GiftChoice",
        null,
        null,
        [
            new CheckoutVolumeGiftOption(OptionA, [new CheckoutVolumeGiftItem(Guid.NewGuid(), 1, "Piece")]),
            new CheckoutVolumeGiftOption(OptionB, [new CheckoutVolumeGiftItem(Guid.NewGuid(), 2, "Piece")])
        ]);

    private static Dictionary<Guid, VolumeGiftOptionAvailability> BothAvailable() => new()
    {
        [OptionA] = VolumeGiftOptionAvailability.Available,
        [OptionB] = VolumeGiftOptionAvailability.Available
    };
}
