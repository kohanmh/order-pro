using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

public sealed class DiscountTierProduct : Entity<Guid>
{
    private DiscountTierProduct()
    {
    }

    private DiscountTierProduct(
        Guid id,
        Guid discountTierId,
        Guid productId,
        int? minQuantity,
        int? maxQuantity,
        bool isRequired) : base(id)
    {
        DiscountTierId = discountTierId;
        ProductId = productId;
        MinQuantity = minQuantity;
        MaxQuantity = maxQuantity;
        IsRequired = isRequired;
    }

    public Guid DiscountTierId { get; private set; }
    public Guid ProductId { get; private set; }
    public int? MinQuantity { get; private set; }
    public int? MaxQuantity { get; private set; }
    public bool IsRequired { get; private set; }
    public DiscountTier Tier { get; private set; } = null!;

    public static Result<DiscountTierProduct> Create(
        Guid discountTierId,
        Guid productId,
        int? minQuantity = null,
        int? maxQuantity = null,
        bool isRequired = false)
    {
        if (discountTierId == Guid.Empty || productId == Guid.Empty)
        {
            return Result.Failure<DiscountTierProduct>(DiscountErrors.InvalidTargeting);
        }

        Result bounds = ValidateBounds(minQuantity, maxQuantity);
        return bounds.IsFailure
            ? Result.Failure<DiscountTierProduct>(bounds.Error)
            : new DiscountTierProduct(Guid.NewGuid(), discountTierId, productId, minQuantity, maxQuantity, isRequired);
    }

    public static DiscountTierProduct Rehydrate(
        Guid id,
        Guid discountTierId,
        Guid productId,
        int? minQuantity = null,
        int? maxQuantity = null,
        bool isRequired = false) =>
        new(id, discountTierId, productId, minQuantity, maxQuantity, isRequired);

    public Result Update(int? minQuantity, int? maxQuantity, bool isRequired)
    {
        Result bounds = ValidateBounds(minQuantity, maxQuantity);
        if (bounds.IsFailure)
        {
            return bounds;
        }

        MinQuantity = minQuantity;
        MaxQuantity = maxQuantity;
        IsRequired = isRequired;
        return Result.Success();
    }

    public bool HasEffectiveCondition =>
        IsRequired || MinQuantity is not null || MaxQuantity is not null;

    public static Result ValidateBounds(int? minQuantity, int? maxQuantity)
    {
        if (minQuantity is int min && min <= 0 || maxQuantity is int max && max <= 0)
        {
            return Result.Failure(DiscountErrors.InvalidProductQuantityBound);
        }

        if (minQuantity is int lower && maxQuantity is int upper && lower > upper)
        {
            return Result.Failure(DiscountErrors.ProductQuantityMinExceedsMax);
        }

        return Result.Success();
    }
}

public sealed record DiscountTierProductCondition(
    Guid ProductId,
    int? MinQuantity = null,
    int? MaxQuantity = null,
    bool IsRequired = false);
