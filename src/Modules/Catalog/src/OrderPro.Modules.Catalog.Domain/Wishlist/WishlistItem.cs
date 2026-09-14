using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Domain.Wishlist;

public sealed class WishlistItem : Entity
{
    private WishlistItem()
    {
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public Guid ProductId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public Product Product { get; private set; } = null!;

    public static Result<WishlistItem> Create(Guid userId, Guid productId, DateTime now)
    {
        if (userId == Guid.Empty || productId == Guid.Empty)
        {
            return Result.Failure<WishlistItem>(WishlistItemErrors.IdentifiersRequired);
        }

        return new WishlistItem
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ProductId = productId,
            CreatedAtUtc = now
        };
    }
}
