using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Shared;

public sealed record DiscountTierGiftItemInput(Guid ProductId, int Quantity, string? Unit);

public sealed record DiscountTierGiftOptionInput(IReadOnlyList<DiscountTierGiftItemInput>? Items);

public sealed record DiscountTierInput(
    string? MinQuantity,
    string? MaxQuantity,
    string? RewardKind,
    decimal? Percent,
    decimal? FixedAmount,
    IReadOnlyList<DiscountTierGiftOptionInput>? GiftOptions);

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
    IReadOnlyList<DiscountTierGiftOptionResponse> GiftOptions);

public sealed record DiscountTierGiftOptionResponse(
    Guid Id,
    IReadOnlyList<DiscountTierGiftItemResponse> Items);

public sealed record DiscountTierGiftItemResponse(Guid ProductId, int Quantity, string Unit);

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

        bool carton = unit == DiscountQuantityUnit.Carton;
        return DiscountQuantityText.TryParse(tier.MinQuantity, carton, out decimal? min)
            && DiscountQuantityText.TryParse(tier.MaxQuantity, carton, out decimal? max)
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
