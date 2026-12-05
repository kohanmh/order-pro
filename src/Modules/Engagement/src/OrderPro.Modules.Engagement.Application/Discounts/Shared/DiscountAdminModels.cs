using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Shared;

public sealed record DiscountTierInput(
    int MinQuantity,
    int MaxQuantity,
    decimal MinAmount,
    decimal MaxAmount,
    decimal Value,
    string? MinQuantityFraction = null,
    string? MaxQuantityFraction = null);

public sealed record DiscountProductRequirementInput(Guid ProductId, int Quantity);

public static class DiscountProductRequirementInputs
{
    public static IReadOnlyList<DiscountProductRequirementInput> Resolve(
        IReadOnlyList<Guid>? productIds,
        IReadOnlyList<DiscountProductRequirementInput>? requirements) =>
        requirements is { Count: > 0 }
            ? requirements
            : (productIds ?? [])
                .Select(id => new DiscountProductRequirementInput(id, 0))
                .ToArray();
}

public sealed record DiscountTierAdminResponse(
    int MinQuantity,
    int MaxQuantity,
    decimal MinAmount,
    decimal MaxAmount,
    decimal Value,
    string? MinQuantityFraction = null,
    string? MaxQuantityFraction = null,
    long? MinQuantityNumerator = null,
    long? MinQuantityDenominator = null,
    long? MaxQuantityNumerator = null,
    long? MaxQuantityDenominator = null);

/// <summary>
/// Form-facing tier bound rules shared by the create/update validators. The domain
/// re-validates everything; these rules exist so bad bounds surface as field errors.
/// </summary>
public static class DiscountTierInputRules
{
    public static bool IsValid(string? quantityUnit, DiscountTierInput tier)
    {
        if (!DiscountQuantityUnits.TryParse(quantityUnit, out DiscountQuantityUnit unit))
        {
            return true;
        }

        if (unit == DiscountQuantityUnit.Piece)
        {
            return string.IsNullOrWhiteSpace(tier.MinQuantityFraction)
                && string.IsNullOrWhiteSpace(tier.MaxQuantityFraction);
        }

        if (tier.MinQuantity != 0 || tier.MaxQuantity != 0)
        {
            return false;
        }

        FractionQuantity? min = null;
        if (!string.IsNullOrWhiteSpace(tier.MinQuantityFraction))
        {
            if (!FractionQuantity.TryParse(tier.MinQuantityFraction, out FractionQuantity parsedMin))
            {
                return false;
            }

            min = parsedMin;
        }

        FractionQuantity? max = null;
        if (!string.IsNullOrWhiteSpace(tier.MaxQuantityFraction))
        {
            if (!FractionQuantity.TryParse(tier.MaxQuantityFraction, out FractionQuantity parsedMax))
            {
                return false;
            }

            max = parsedMax;
        }

        // Same "some bound must exist" rule the domain enforces in DiscountTier.CreateCarton.
        bool hasBound = min is { IsZero: false } || max is not null || tier.MinAmount + tier.MaxAmount != 0;
        return hasBound && (min is null || max is null || max.Value.CompareTo(min.Value) >= 0);
    }
}

public sealed record DiscountProductAdminResponse(Guid Id, string Name, int Quantity);

public sealed record DiscountVendorAdminResponse(Guid Id, string Name);

public sealed record DiscountCategoryAdminResponse(Guid Id, string Name);

public sealed record DiscountCustomerAdminResponse(Guid Id, string Name);

public sealed record DiscountCustomerCategoryAdminResponse(Guid Id, string Name);

public sealed record DiscountStoreCategoryAdminResponse(Guid Id, string Name);

public sealed record DiscountAdminResponse(
    Guid Id,
    string Name,
    bool IsActive,
    string RowVersion,
    string Code,
    string ValueKind,
    decimal Value,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc
);
