
using OrderPro.Modules.Catalog.Domain.WishlistItems;
namespace OrderPro.Modules.Catalog.UnitTests.Wishlist;

public sealed class WishlistItemTests
{
    [Fact]
    public void Create_requires_user_and_product()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Assert.True(WishlistItem.Create(Guid.Empty, Guid.NewGuid(), now).IsFailure);
        Assert.True(WishlistItem.Create(Guid.NewGuid(), Guid.Empty, now).IsFailure);
        Assert.True(WishlistItem.Create(Guid.NewGuid(), Guid.NewGuid(), now).IsSuccess);
    }
}
