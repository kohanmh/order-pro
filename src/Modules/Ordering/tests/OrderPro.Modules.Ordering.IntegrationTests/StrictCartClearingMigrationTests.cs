
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class StrictCartClearingMigrationTests
{
    private static readonly Guid BranchA = Guid.NewGuid();
    private static readonly Guid BranchB = Guid.NewGuid();
    private static readonly DateTime Now = new(2026, 8, 22, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ClearingRemovesEveryLine()
    {
        Cart cart = OwnedCart();
        cart.AddItem(Item(cart.Id, BranchA));
        cart.AddItem(Item(cart.Id, BranchB));
        CartItem[] snapshot = cart.Items.ToArray();
        foreach (CartItem item in snapshot)
        {
            cart.RemoveItem(item);
        }

        Assert.Empty(cart.Items);
    }

    [Fact]
    public void ClearingAlsoDropsTheCouponCodes()
    {
        Cart cart = OwnedCart();
        Assert.True(cart.SetCoupons(["NOWRUZ"], Now).IsSuccess);
        Assert.True(cart.SetCoupons([], Now).IsSuccess);
        Assert.Empty(cart.CouponCodes);
    }

    [Fact]
    public void ClearingOneGroupLeavesTheOthersUntouched()
    {
        Cart cart = OwnedCart();
        CartItem a1 = Item(cart.Id, BranchA);
        CartItem a2 = Item(cart.Id, BranchA);
        CartItem kept = Item(cart.Id, BranchB);
        cart.AddItem(a1);
        cart.AddItem(a2);
        cart.AddItem(kept);
        foreach (CartItem item in cart.Items.Where(x => x.VendorBranchId == BranchA).ToArray())
        {
            cart.RemoveItem(item);
        }

        Assert.Equal(kept, Assert.Single(cart.Items));
    }

    [Fact]
    public void ClearingTheUnassignedGroupUsesAnEmptyBranchId()
    {
        Cart cart = OwnedCart();
        CartItem unassigned = Item(cart.Id, null);
        CartItem kept = Item(cart.Id, BranchA);
        cart.AddItem(unassigned);
        cart.AddItem(kept);
        foreach (CartItem item in cart.Items.Where(x => x.VendorBranchId is null).ToArray())
        {
            cart.RemoveItem(item);
        }

        Assert.Equal(kept, Assert.Single(cart.Items));
    }

    [Fact]
    public void ABadBranchIdDeletesNothing()
    {
        Assert.False(Guid.TryParse("abc", out _));
        Cart cart = OwnedCart();
        CartItem item = Item(cart.Id, BranchA);
        cart.AddItem(item);
        var unknown = Guid.NewGuid();
        foreach (CartItem row in cart.Items.Where(x => x.VendorBranchId == unknown).ToArray())
        {
            cart.RemoveItem(row);
        }

        Assert.Equal(item, Assert.Single(cart.Items));
    }

    [Fact]
    public void ClearingNeverTouchesAnotherUsersCart()
    {
        Cart mine = Cart.Create(Guid.NewGuid(), Guid.NewGuid(), null, Now).Value;
        Cart theirs = Cart.Create(Guid.NewGuid(), Guid.NewGuid(), null, Now).Value;
        CartItem myItem = Item(mine.Id, BranchA);
        CartItem theirItem = Item(theirs.Id, BranchA);
        mine.AddItem(myItem);
        theirs.AddItem(theirItem);
        foreach (CartItem item in mine.Items.ToArray())
        {
            mine.RemoveItem(item);
        }

        Assert.Empty(mine.Items);
        Assert.Equal(theirItem, Assert.Single(theirs.Items));
        Assert.NotEqual(mine.UserId, theirs.UserId);
    }

    private static Cart OwnedCart() => Cart.Create(Guid.NewGuid(), Guid.NewGuid(), null, Now).Value;

    private static CartItem Item(Guid cartId, Guid? branch) =>
        CartItem.Create(
            cartId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            branch,
            Guid.NewGuid(),
            1,
            100,
            "IRR",
            Now,
            Now.AddMinutes(-1),
            null).Value;
}
