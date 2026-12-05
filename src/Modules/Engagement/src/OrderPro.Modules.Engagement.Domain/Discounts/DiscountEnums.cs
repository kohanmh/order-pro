namespace OrderPro.Modules.Engagement.Domain.Discounts;

public enum PromotionValueKind
{
    Fixed = 1,
    Percent = 2
}

public enum ReservationState
{
    Reserved = 1,
    Committed = 2,
    Released = 3
}

public enum DiscountCategory
{
    Product,
    Cart,
    Payment,
    Combo,
    Volume
}

public enum DiscountQuantityUnit
{
    Piece,
    Carton
}

public static class DiscountQuantityUnits
{
    public static bool TryParse(string? value, out DiscountQuantityUnit unit)
    {
        string text = (value ?? string.Empty).Trim();
        if (text.Equals(nameof(DiscountQuantityUnit.Piece), StringComparison.OrdinalIgnoreCase))
        {
            unit = DiscountQuantityUnit.Piece;
            return true;
        }

        if (text.Equals(nameof(DiscountQuantityUnit.Carton), StringComparison.OrdinalIgnoreCase))
        {
            unit = DiscountQuantityUnit.Carton;
            return true;
        }

        unit = default;
        return false;
    }

    public static DiscountQuantityUnit Parse(string? value) =>
        TryParse(value, out DiscountQuantityUnit unit) ? unit : DiscountQuantityUnit.Piece;
}

public enum DiscountReservationState
{
    Reserved,
    Committed,
    Released
}
