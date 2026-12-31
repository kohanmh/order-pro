using OrderPro.Modules.Ordering.Domain.Carts.CartItems;

namespace OrderPro.Modules.Ordering.Domain.Carts;

public sealed class Cart : AggregateRoot<Guid>
{
    private readonly List<CartItem> _items = [];

    private Cart()
    {
    }

    private Cart(Guid id, Guid userId, Guid customerId, Guid? storeId, DateTime now)
        : base(id)
    {
        UserId = userId;
        CustomerId = customerId;
        StoreId = storeId;
        CouponCodes = string.Empty;
        CreatedAtUtc = now;
        UpdatedAtUtc = now;
    }

    public Guid UserId { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid? StoreId { get; private set; }
    public string CouponCodes { get; private set; } = null!;
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyCollection<CartItem> Items => _items.AsReadOnly();

    public static Result<Cart> Create(Guid userId, Guid customerId, Guid? storeId, DateTime now)
    {
        if (userId == Guid.Empty || customerId == Guid.Empty)
        {
            return Result.Failure<Cart>(CartErrors.IdentifiersRequired);
        }

        return new Cart(Guid.NewGuid(), userId, customerId, storeId, now);
    }

    public void AddItem(CartItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        _items.Add(item);
    }

    public void RemoveItem(CartItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        _items.Remove(item);
    }

    public CartItem? FindItem(Guid itemId) => _items.FirstOrDefault(x => x.Id == itemId);

    public Result SetCoupons(IEnumerable<string> codes, DateTime now)
    {
        string[] normalized = codes
            .Select(x => (x ?? string.Empty).Trim().ToUpperInvariant())
            .Where(x => x.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();

        if (normalized.Length > 5 || normalized.Any(x => x.Length > 64) || string.Join(',', normalized).Length > 255)
        {
            return Result.Failure(CartErrors.InvalidCoupons);
        }

        CouponCodes = string.Join(',', normalized);
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public void Touch(DateTime now) => UpdatedAtUtc = now;
}
