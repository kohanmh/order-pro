using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Shared;

public sealed record DiscountTierGiftItemInput(Guid ProductId, int Quantity, string? Unit);

public sealed record DiscountTierGiftOptionInput(
    IReadOnlyList<DiscountTierGiftItemInput>? Items,
    string? Title = null);

public sealed record DiscountTierInput(
    string? MinQuantity,
    string? MaxQuantity,
    string? RewardKind,
    decimal? Percent,
    decimal? FixedAmount,
    IReadOnlyList<DiscountTierGiftOptionInput>? GiftOptions,
    int? TierOrder = null,
    string? CalculationBasis = null,
    IReadOnlyList<Guid>? ProductIds = null,
    string? MinValue = null,
    string? MaxValue = null);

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
    Guid Id,
    decimal? MinQuantity,
    decimal? MaxQuantity,
    string RewardKind,
    decimal? Percent,
    decimal? FixedAmount,
    IReadOnlyList<DiscountTierGiftOptionResponse> GiftOptions,
    int TierOrder = 0,
    string CalculationBasis = "Unit",
    IReadOnlyList<Guid>? ProductIds = null);

public sealed record DiscountTierGiftOptionResponse(
    Guid Id,
    IReadOnlyList<DiscountTierGiftItemResponse> Items,
    string Title = "");

public sealed record DiscountTierGiftItemResponse(Guid ProductId, int Quantity, string Unit);

/// <summary>
/// Form-facing tier bound rules shared by the create/update validators. The domain
/// re-validates everything; these rules exist so bad bounds surface as field errors.
/// </summary>
public static class DiscountTierInputRules
{
    public static bool IsValid(string? category, string? quantityUnit, DiscountTierInput tier)
    {
        _ = quantityUnit;
        if (!string.Equals(category, nameof(DiscountCategory.Volume), StringComparison.OrdinalIgnoreCase)
            || !VolumeCalculationBases.TryParse(tier.CalculationBasis, out VolumeCalculationBasis basis)
            || tier.TierOrder is not int order
            || order <= 0
            || tier.ProductIds is not { Count: > 0 })
        {
            return false;
        }

        bool carton = basis == VolumeCalculationBasis.Carton;
        string? minText = tier.MinValue ?? tier.MinQuantity;
        string? maxText = tier.MaxValue ?? tier.MaxQuantity;
        return DiscountQuantityText.TryParse(minText, carton, out decimal? min)
            && DiscountQuantityText.TryParse(maxText, carton, out decimal? max)
            && min is > 0
            && (max is null || max >= min)
            && VolumeTierRewardKinds.TryParse(tier.RewardKind, out _);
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
