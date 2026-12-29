namespace OrderPro.BuildingBlocks.Domain;

/// <summary>How a present offer minimum combines with the product minimum.</summary>
public enum OrderMinimumCombination
{
    /// <summary>Both minima are required. Effective minimum is the larger valid value.</summary>
    Simultaneous = 0,

    /// <summary>A present offer minimum replaces the product minimum. Absent offer falls back to the product minimum.</summary>
    OfferWhenPresent = 1
}

/// <summary>Replace sets a final quantity. Add combines current and added. Decrease removes whole packs.</summary>
public enum OrderQuantityOperation
{
    Replace = 0,
    Add = 1,
    Decrease = 2
}

/// <summary>Pure quantity decision. No I/O.</summary>
public sealed record OrderQuantityDecision(
    int EffectiveMinimum,
    int? FirstValidQuantity,
    int PackSize,
    int? Maximum,
    bool CanPurchase,
    bool IsValid,
    bool RequiresDelete,
    int? FinalQuantity,
    string? RejectionCode);

/// <summary>
/// Integer order-quantity bounds. Maximum 0 or null means unlimited.
/// Offer minimum null or not positive means the offer minimum is absent.
/// Invalid pack or minimum is rejected and is not coerced to 1.
/// </summary>
public static class OrderQuantityMath
{
    public const string RulesInvalid = "order_quantity_rules_invalid";
    public const string BelowMinimum = "order_quantity_below_minimum";
    public const string AboveMaximum = "order_quantity_above_maximum";
    public const string NotPackMultiple = "order_quantity_not_pack_multiple";
    public const string PurchaseImpossible = "order_quantity_purchase_impossible";
    public const string Overflow = "order_quantity_overflow";
    public const string DeleteRequired = "order_quantity_delete_required";

    public static OrderQuantityDecision Describe(
        int productMinimum,
        int? offerMinimum,
        int productMaximum,
        int? offerMaximum,
        int packSize,
        OrderMinimumCombination combination)
    {
        if (productMinimum < 1 || packSize < 1 || productMaximum < 0 || offerMaximum is < 0)
        {
            return Invalid(packSize, RulesInvalid);
        }

        if (offerMinimum is < 0)
        {
            return Invalid(packSize, RulesInvalid);
        }

        int? presentOffer = offerMinimum is > 0 ? offerMinimum : null;
        int effectiveMinimum = productMinimum;
        if (presentOffer is int offerMinimumValue)
        {
            effectiveMinimum = combination == OrderMinimumCombination.OfferWhenPresent
                ? offerMinimumValue
                : Math.Max(productMinimum, offerMinimumValue);
        }

        int? maximum = SmallestActiveMaximum(productMaximum, offerMaximum);
        if (!TryFirstPackMultiple(effectiveMinimum, packSize, out int firstValid))
        {
            return Invalid(packSize, Overflow);
        }

        bool canPurchase = maximum is null || firstValid <= maximum.Value;
        return new OrderQuantityDecision(
            effectiveMinimum,
            firstValid,
            packSize,
            maximum,
            canPurchase,
            canPurchase,
            false,
            canPurchase ? firstValid : null,
            canPurchase ? null : PurchaseImpossible);
    }

    public static OrderQuantityDecision Evaluate(
        int productMinimum,
        int? offerMinimum,
        int productMaximum,
        int? offerMaximum,
        int packSize,
        int quantity,
        int currentQuantity,
        OrderQuantityOperation operation,
        OrderMinimumCombination combination)
    {
        OrderQuantityDecision bounds = Describe(
            productMinimum, offerMinimum, productMaximum, offerMaximum, packSize, combination);
        if (bounds.RejectionCode == RulesInvalid || bounds.RejectionCode == Overflow)
        {
            return bounds;
        }

        if (!bounds.CanPurchase)
        {
            return bounds with { IsValid = false, FinalQuantity = null, RejectionCode = PurchaseImpossible };
        }

        if (operation == OrderQuantityOperation.Add)
        {
            return EvaluateAdd(bounds, currentQuantity, quantity);
        }

        if (operation == OrderQuantityOperation.Decrease)
        {
            return EvaluateDecrease(bounds, currentQuantity, quantity);
        }

        return ValidateFinal(bounds, quantity);
    }

    public static bool TryFirstPackMultiple(int minimum, int packSize, out int firstValid)
    {
        firstValid = 0;
        if (minimum < 1 || packSize < 1)
        {
            return false;
        }

        int remainder = minimum % packSize;
        if (remainder == 0)
        {
            firstValid = minimum;
            return true;
        }

        int add = packSize - remainder;
        if (minimum > int.MaxValue - add)
        {
            return false;
        }

        firstValid = minimum + add;
        return true;
    }

    private static OrderQuantityDecision EvaluateAdd(OrderQuantityDecision bounds, int currentQuantity, int addedQuantity)
    {
        if (currentQuantity < 0 || addedQuantity < 1)
        {
            return bounds with { IsValid = false, FinalQuantity = null, RejectionCode = RulesInvalid };
        }

        int finalQuantity;
        try
        {
            finalQuantity = checked(currentQuantity + addedQuantity);
        }
        catch (OverflowException)
        {
            return bounds with { IsValid = false, FinalQuantity = null, RejectionCode = Overflow };
        }

        return ValidateFinal(bounds, finalQuantity);
    }

    private static OrderQuantityDecision EvaluateDecrease(OrderQuantityDecision bounds, int currentQuantity, int removedQuantity)
    {
        if (currentQuantity < 1 || removedQuantity < 1)
        {
            return bounds with { IsValid = false, FinalQuantity = null, RejectionCode = RulesInvalid };
        }

        int next = currentQuantity - removedQuantity;
        if (next <= 0 || next < bounds.FirstValidQuantity)
        {
            return bounds with
            {
                IsValid = false,
                RequiresDelete = true,
                FinalQuantity = 0,
                RejectionCode = DeleteRequired
            };
        }

        return ValidateFinal(bounds, next);
    }

    private static OrderQuantityDecision ValidateFinal(OrderQuantityDecision bounds, int quantity)
    {
        if (quantity < bounds.EffectiveMinimum || bounds.FirstValidQuantity is int first && quantity < first)
        {
            return bounds with { IsValid = false, FinalQuantity = null, RejectionCode = BelowMinimum };
        }

        if (bounds.Maximum is int maximum && quantity > maximum)
        {
            return bounds with { IsValid = false, FinalQuantity = null, RejectionCode = AboveMaximum };
        }

        if (quantity % bounds.PackSize != 0)
        {
            return bounds with { IsValid = false, FinalQuantity = null, RejectionCode = NotPackMultiple };
        }

        return bounds with { IsValid = true, FinalQuantity = quantity, RejectionCode = null };
    }

    private static int? SmallestActiveMaximum(int productMaximum, int? offerMaximum)
    {
        int? product = productMaximum > 0 ? productMaximum : null;
        int? offer = offerMaximum is > 0 ? offerMaximum : null;
        if (product is null)
        {
            return offer;
        }

        if (offer is null)
        {
            return product;
        }

        return Math.Min(product.Value, offer.Value);
    }

    private static OrderQuantityDecision Invalid(int packSize, string code) =>
        new(0, null, packSize, null, false, false, false, null, code);
}
