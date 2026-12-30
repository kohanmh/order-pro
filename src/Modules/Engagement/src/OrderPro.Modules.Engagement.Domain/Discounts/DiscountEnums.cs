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
    Carton,
    Rial
}

public enum VolumeTierRewardKind
{
    Percent = 1,
    FixedAmount = 2,
    GiftChoice = 3
}

#pragma warning disable CA1028 // Spec requires byte-backed enum mapped to tinyint.
public enum VolumeRewardScope : byte
{
    QualifiedProducts = 0,
    AllPresentTierProducts = 1
}
#pragma warning restore CA1028

public static class VolumeRewardScopes
{
    public static bool TryParse(string? value, out VolumeRewardScope scope)
    {
        string text = (value ?? string.Empty).Trim();
        if (text.Length == 0
            || text.Equals(nameof(VolumeRewardScope.QualifiedProducts), StringComparison.OrdinalIgnoreCase)
            || text.Equals("0", StringComparison.Ordinal))
        {
            scope = VolumeRewardScope.QualifiedProducts;
            return true;
        }

        if (text.Equals(nameof(VolumeRewardScope.AllPresentTierProducts), StringComparison.OrdinalIgnoreCase)
            || text.Equals("AllPresentProducts", StringComparison.OrdinalIgnoreCase)
            || text.Equals("1", StringComparison.Ordinal))
        {
            scope = VolumeRewardScope.AllPresentTierProducts;
            return true;
        }

        scope = default;
        return false;
    }
}

/// <summary>
/// Per-tier volume basis. Wire aliases Piece/Unit and Rial/Amount stay accepted
/// so existing clients and the new contract resolve to the same calculation.
/// </summary>
public enum VolumeCalculationBasis
{
    Unit = 1,
    Carton = 2,
    Amount = 3,
    None = 4
}

public static class VolumeCalculationBases
{
    public static bool TryParse(string? value, out VolumeCalculationBasis basis)
    {
        string text = (value ?? string.Empty).Trim();
        if (text.Equals(nameof(VolumeCalculationBasis.Unit), StringComparison.OrdinalIgnoreCase)
            || text.Equals(nameof(DiscountQuantityUnit.Piece), StringComparison.OrdinalIgnoreCase))
        {
            basis = VolumeCalculationBasis.Unit;
            return true;
        }

        if (text.Equals(nameof(VolumeCalculationBasis.Carton), StringComparison.OrdinalIgnoreCase))
        {
            basis = VolumeCalculationBasis.Carton;
            return true;
        }

        if (text.Equals(nameof(VolumeCalculationBasis.Amount), StringComparison.OrdinalIgnoreCase)
            || text.Equals(nameof(DiscountQuantityUnit.Rial), StringComparison.OrdinalIgnoreCase))
        {
            basis = VolumeCalculationBasis.Amount;
            return true;
        }

        if (text.Equals(nameof(VolumeCalculationBasis.None), StringComparison.OrdinalIgnoreCase))
        {
            basis = VolumeCalculationBasis.None;
            return true;
        }

        basis = default;
        return false;
    }

    public static DiscountQuantityUnit ToQuantityUnit(VolumeCalculationBasis basis) =>
        basis switch
        {
            VolumeCalculationBasis.Carton => DiscountQuantityUnit.Carton,
            VolumeCalculationBasis.Amount => DiscountQuantityUnit.Rial,
            VolumeCalculationBasis.Unit => DiscountQuantityUnit.Piece,
            _ => throw new InvalidOperationException($"Volume calculation basis '{basis}' has no quantity unit.")
        };

    public static string ToWire(VolumeCalculationBasis basis) => basis.ToString();
}

public static class VolumeTierRewardKinds
{
    public static bool TryParse(string? value, out VolumeTierRewardKind kind)
    {
        string text = (value ?? string.Empty).Trim();
        if (text.Equals(nameof(VolumeTierRewardKind.Percent), StringComparison.OrdinalIgnoreCase))
        {
            kind = VolumeTierRewardKind.Percent;
            return true;
        }

        if (text.Equals(nameof(VolumeTierRewardKind.FixedAmount), StringComparison.OrdinalIgnoreCase))
        {
            kind = VolumeTierRewardKind.FixedAmount;
            return true;
        }

        if (text.Equals(nameof(VolumeTierRewardKind.GiftChoice), StringComparison.OrdinalIgnoreCase))
        {
            kind = VolumeTierRewardKind.GiftChoice;
            return true;
        }

        kind = default;
        return false;
    }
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

        if (text.Equals(nameof(DiscountQuantityUnit.Rial), StringComparison.OrdinalIgnoreCase))
        {
            unit = DiscountQuantityUnit.Rial;
            return true;
        }

        unit = default;
        return false;
    }

    public static DiscountQuantityUnit Parse(string? value) =>
        TryParse(value, out DiscountQuantityUnit unit)
            ? unit
            : throw new FormatException($"Unknown discount quantity unit: {value}");
}

public enum DiscountReservationState
{
    Reserved,
    Committed,
    Released
}
