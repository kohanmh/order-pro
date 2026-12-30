using OrderPro.Modules.Pricing.Domain.VendorPrices;

namespace OrderPro.Modules.Pricing.Domain.VendorPriceHistories;

public sealed class VendorPriceHistory : AggregateRoot<Guid>
{
    private VendorPriceHistory()
    {
    }
    private VendorPriceHistory(
            Guid id,
            Guid vendorPriceId,
            Guid vendorProductId,
            Guid? customerId,
            Guid? storeId,
            int minimumQuantity,
            decimal price,
            decimal unitCost,
            DateTime validFromUtc,
            DateTime? validUntilUtc,
            bool isActive,
            string changeKind,
            Guid? changedByUserId,
            DateTime changedAtUtc) : base(id)
    {
        VendorPriceId = vendorPriceId;
        VendorProductId = vendorProductId;
        CustomerId = customerId;
        StoreId = storeId;
        MinimumQuantity = minimumQuantity;
        Price = price;
        UnitCost = unitCost;
        ValidFromUtc = validFromUtc;
        ValidUntilUtc = validUntilUtc;
        IsActive = isActive;
        ChangeKind = changeKind.Trim();
        ChangedByUserId = changedByUserId is Guid userId && userId != Guid.Empty ? userId : null;
        ChangedAtUtc = changedAtUtc;
    }
    public Guid VendorPriceId { get; private set; }
    public Guid VendorProductId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public Guid? StoreId { get; private set; }
    public int MinimumQuantity { get; private set; }
    public decimal Price { get; private set; }
    public decimal UnitCost { get; private set; }
    public DateTime ValidFromUtc { get; private set; }
    public DateTime? ValidUntilUtc { get; private set; }
    public bool IsActive { get; private set; }
    public string ChangeKind { get; private set; } = null!;
    public Guid? ChangedByUserId { get; private set; }
    public DateTime ChangedAtUtc { get; private set; }

    public static VendorPriceHistory Capture(
        VendorPrice price,
        string changeKind,
        DateTime changedAtUtc,
        Guid? changedByUserId = null)
    {
        return new VendorPriceHistory(
            Guid.NewGuid(),
            price.Id,
            price.VendorProductId,
            price.CustomerId,
            price.StoreId,
            price.MinimumQuantity,
            price.Price,
            price.UnitCost,
            price.ValidFromUtc,
            price.ValidUntilUtc,
            price.IsActive,
            changeKind,
            changedByUserId,
            changedAtUtc);
    }
}
