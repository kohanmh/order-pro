using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Pricing.Domain.VendorPrices;

public sealed class VendorPriceHistory : Entity
{
    private VendorPriceHistory()
    {
    }

    public Guid Id { get; private set; }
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
        return new VendorPriceHistory
        {
            Id = Guid.NewGuid(),
            VendorPriceId = price.Id,
            VendorProductId = price.VendorProductId,
            CustomerId = price.CustomerId,
            StoreId = price.StoreId,
            MinimumQuantity = price.MinimumQuantity,
            Price = price.Price,
            UnitCost = price.UnitCost,
            ValidFromUtc = price.ValidFromUtc,
            ValidUntilUtc = price.ValidUntilUtc,
            IsActive = price.IsActive,
            ChangeKind = changeKind.Trim(),
            ChangedByUserId = changedByUserId is Guid userId && userId != Guid.Empty ? userId : null,
            ChangedAtUtc = changedAtUtc
        };
    }
}
