
using OrderPro.Modules.Catalog.Domain.Products;
namespace OrderPro.Modules.Catalog.Domain.WishlistItems;

public sealed class WishlistItem : AggregateRoot<Guid>
{
    private WishlistItem()
    {
    }

    private WishlistItem(Guid id, Guid userId, Guid productId, DateTime now)
        : base(id)
    {
        UserId = userId;
        ProductId = productId;
        CreatedAtUtc = now;
    }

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

        return new WishlistItem(Guid.NewGuid(), userId, productId, now);
    }
}
