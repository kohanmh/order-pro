using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Domain.Carts.CartItems;

public sealed class CartItem : Entity<Guid>
{
    private CartItem()
    {
    }

    private CartItem(
        Guid id,
        Guid cartId,
        Guid productId,
        Guid vendorProductId,
        Guid vendorId,
        Guid? vendorBranchId)
        : base(id)
    {
        CartId = cartId;
        ProductId = productId;
        VendorProductId = vendorProductId;
        VendorId = vendorId;
        VendorBranchId = vendorBranchId;
    }

    public Guid CartId { get; private set; }
    public Guid ProductId { get; private set; }
    public Guid VendorProductId { get; private set; }
    public Guid VendorId { get; private set; }
    public Guid? VendorBranchId { get; private set; }
    public Guid PriceId { get; private set; }
    public int Quantity { get; private set; }
    public int ProductMinimumQuantity { get; private set; }
    public int ProductMaximumQuantity { get; private set; }
    public int PackSize { get; private set; }
    public int OfferMinimumQuantity { get; private set; }
    public long UnitPriceMinorUnits { get; private set; }
    public string Currency { get; private set; } = null!;
    public DateTime PricedAtUtc { get; private set; }
    public DateTime PriceValidFromUtc { get; private set; }
    public DateTime? PriceValidUntilUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];
    public long TotalMinorUnits => checked(UnitPriceMinorUnits * Quantity);

    public Cart Cart { get; private set; } = null!;

    public static Result<CartItem> Create(
        Guid cartId,
        Guid productId,
        Guid vendorProductId,
        Guid vendorId,
        Guid? vendorBranchId,
        Guid priceId,
        int quantity,
        long price,
        string currency,
        DateTime pricedAt,
        DateTime validFrom,
        DateTime? validUntil,
        int productMinimum = 1,
        int productMaximum = 0,
        int packSize = 1,
        int offerMinimum = 1)
    {
        var item = new CartItem(
            Guid.NewGuid(),
            cartId,
            productId,
            vendorProductId,
            vendorId,
            vendorBranchId);

        Result configured = item.ReplaceQuote(
            quantity,
            priceId,
            price,
            currency,
            pricedAt,
            validFrom,
            validUntil,
            productMinimum,
            productMaximum,
            packSize,
            offerMinimum);

        return configured.IsFailure ? Result.Failure<CartItem>(configured.Error) : item;
    }

    public Result ReplaceQuote(
        int quantity,
        Guid priceId,
        long price,
        string currency,
        DateTime pricedAt,
        DateTime validFrom,
        DateTime? validUntil,
        int productMinimum = 1,
        int productMaximum = 0,
        int packSize = 1,
        int offerMinimum = 1)
    {
        if (VendorId == Guid.Empty)
        {
            return Result.Failure(CartErrors.VendorRequired);
        }

        if (price < 0)
        {
            return Result.Failure(CartErrors.NegativePrice);
        }

        if (pricedAt < validFrom || validUntil.HasValue && pricedAt >= validUntil)
        {
            return Result.Failure(CartErrors.InvalidQuoteWindow);
        }

        ProductMinimumQuantity = productMinimum;
        ProductMaximumQuantity = productMaximum;
        PackSize = packSize;
        OfferMinimumQuantity = offerMinimum > 0 ? offerMinimum : productMinimum;
        Result quantityResult = ValidateQuantity(quantity);
        if (quantityResult.IsFailure)
        {
            return quantityResult;
        }

        Quantity = quantity;
        PriceId = priceId;
        UnitPriceMinorUnits = price;
        Currency = currency.Trim().ToUpperInvariant();
        PricedAtUtc = pricedAt;
        PriceValidFromUtc = validFrom;
        PriceValidUntilUtc = validUntil;
        return Result.Success();
    }

    public Result<bool> DecrementOnePack()
    {
        OrderQuantityDecision decision = OrderQuantityMath.Evaluate(
            ProductMinimumQuantity,
            OfferMinimumQuantity,
            ProductMaximumQuantity,
            offerMaximum: null,
            PackSize,
            PackSize,
            Quantity,
            OrderQuantityOperation.Decrease,
            OrderMinimumCombination.OfferWhenPresent);
        if (decision.RequiresDelete)
        {
            return false;
        }

        if (!decision.IsValid || decision.FinalQuantity is not int next)
        {
            return Result.Failure<bool>(CartErrors.InvalidQuantity);
        }

        Quantity = next;
        return true;
    }

    public bool IsQuoteValid(DateTime now) =>
        now >= PriceValidFromUtc && (!PriceValidUntilUtc.HasValue || now < PriceValidUntilUtc);

    private Result ValidateQuantity(int quantity)
    {
        if (ProductMinimumQuantity < 1 || ProductMaximumQuantity < 0 || PackSize < 1 || OfferMinimumQuantity < 1)
        {
            return Result.Failure(CartErrors.InvalidQuantityRules);
        }

        OrderQuantityDecision decision = OrderQuantityMath.Evaluate(
            ProductMinimumQuantity,
            OfferMinimumQuantity,
            ProductMaximumQuantity,
            offerMaximum: null,
            PackSize,
            quantity,
            currentQuantity: 0,
            OrderQuantityOperation.Replace,
            OrderMinimumCombination.OfferWhenPresent);
        if (!decision.IsValid)
        {
            return Result.Failure(CartErrors.InvalidQuantity);
        }

        return Result.Success();
    }
}
