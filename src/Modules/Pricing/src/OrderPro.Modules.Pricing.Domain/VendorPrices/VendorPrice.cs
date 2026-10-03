using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Domain.VendorProducts;

namespace OrderPro.Modules.Pricing.Domain.VendorPrices;

public sealed class VendorPrice : Entity
{
    public const decimal MaximumMoney = 9_999_999_999_999.99m;

    private VendorPrice()
    {
    }

    public Guid Id { get; private set; }
    public Guid VendorProductId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public Guid? StoreId { get; private set; }
    public int MinimumQuantity { get; private set; }
    public decimal Price { get; private set; }
    public decimal UnitCost { get; private set; }
    public DateTime ValidFromUtc { get; private set; }
    public DateTime? ValidUntilUtc { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public VendorProduct VendorProduct { get; private set; } = null!;

    public static Result<VendorPrice> Create(
        Guid vendorProductId,
        Guid? customerId,
        Guid? storeId,
        int minimumQuantity,
        decimal price,
        decimal unitCost,
        DateTime validFromUtc,
        DateTime? validUntilUtc,
        DateTime now)
    {
        if (vendorProductId == Guid.Empty)
        {
            return Result.Failure<VendorPrice>(VendorPriceErrors.VendorProductRequired);
        }

        var vendorPrice = new VendorPrice
        {
            Id = Guid.NewGuid(),
            VendorProductId = vendorProductId,
            CustomerId = customerId,
            StoreId = storeId,
            IsActive = true,
            CreatedAtUtc = now
        };

        Result configured = vendorPrice.Configure(
            minimumQuantity,
            price,
            unitCost,
            validFromUtc,
            validUntilUtc,
            true);

        return configured.IsFailure
            ? Result.Failure<VendorPrice>(configured.Error)
            : vendorPrice;
    }

    public Result Configure(
        int minimum,
        decimal price,
        decimal unitCost,
        DateTime validFromUtc,
        DateTime? validUntilUtc,
        bool isActive)
    {
        if (StoreId.HasValue && !CustomerId.HasValue)
        {
            return Result.Failure(VendorPriceErrors.StoreRequiresCustomer);
        }

        if (minimum < 1)
        {
            return Result.Failure(VendorPriceErrors.InvalidMinimumQuantity);
        }

        if (price < 0)
        {
            return Result.Failure(VendorPriceErrors.NegativePrice);
        }

        if (unitCost < 0)
        {
            return Result.Failure(VendorPriceErrors.NegativeUnitCost);
        }

        if (price > MaximumMoney || unitCost > MaximumMoney)
        {
            return Result.Failure(VendorPriceErrors.MonetaryValueTooLarge);
        }

        if (validUntilUtc.HasValue && validUntilUtc.Value <= validFromUtc)
        {
            return Result.Failure(VendorPriceErrors.InvalidValidityWindow);
        }

        MinimumQuantity = minimum;
        Price = decimal.Round(price, 2, MidpointRounding.ToEven);
        UnitCost = decimal.Round(unitCost, 2, MidpointRounding.ToEven);
        ValidFromUtc = validFromUtc;
        ValidUntilUtc = validUntilUtc;
        IsActive = isActive;
        return Result.Success();
    }

    public Result SetActive(bool isActive)
    {
        IsActive = isActive;
        return Result.Success();
    }

    public void Deactivate() => IsActive = false;
}
