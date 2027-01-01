using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.Application.Discounts.Shared;

public sealed record DiscountTierGiftItemInput(Guid ProductId, int Quantity, string? Unit);

public sealed record DiscountTierGiftOptionInput(
    IReadOnlyList<DiscountTierGiftItemInput>? Items,
    string? Title = null);

public sealed record DiscountTierProductInput(
    Guid ProductId,
    int? MinQuantity = null,
    int? MaxQuantity = null,
    bool IsRequired = false);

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
    string? MaxValue = null,
    int? MinDistinctProducts = null,
    int? MaxDistinctProducts = null,
    string? MinCartons = null,
    string? MaxCartons = null,
    string? MinAmount = null,
    string? MaxAmount = null,
    string? RewardScope = null,
    IReadOnlyList<DiscountTierProductInput>? Products = null);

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
    IReadOnlyList<Guid>? ProductIds = null,
    int? MinDistinctProducts = null,
    int? MaxDistinctProducts = null,
    decimal? MinCartons = null,
    decimal? MaxCartons = null,
    long? MinAmount = null,
    long? MaxAmount = null,
    string RewardScope = "QualifiedProducts",
    IReadOnlyList<DiscountTierProductAdminResponse>? Products = null);

public sealed record DiscountTierProductAdminResponse(
    Guid ProductId,
    int? MinQuantity,
    int? MaxQuantity,
    bool IsRequired);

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
    public static bool IsValid(string? category, DiscountTierInput tier)
    {
        if (!string.Equals(category, nameof(DiscountCategory.Volume), StringComparison.OrdinalIgnoreCase)
            || tier.TierOrder is not int order
            || order <= 0)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(tier.CalculationBasis)
            && tier.Products is not { Count: > 0 }
            && string.IsNullOrWhiteSpace(tier.MinCartons)
            && string.IsNullOrWhiteSpace(tier.MaxCartons)
            && string.IsNullOrWhiteSpace(tier.MinAmount)
            && string.IsNullOrWhiteSpace(tier.MaxAmount))
        {
            return false;
        }

        if (!TryReadProducts(tier, out IReadOnlyList<DiscountTierProductCondition> products)
            || !VolumeTierRewardKinds.TryParse(tier.RewardKind, out _)
            || !VolumeRewardScopes.TryParse(tier.RewardScope, out _))
        {
            return false;
        }

        if (!TryParseWhole(tier.MinQuantity ?? tier.MinValue, out int? minQuantity)
            || !TryParseWhole(tier.MaxQuantity ?? tier.MaxValue, out int? maxQuantity)
            || !TryParseCarton(tier.MinCartons, out decimal? minCartons)
            || !TryParseCarton(tier.MaxCartons, out decimal? maxCartons)
            || !TryParseAmount(tier.MinAmount, out long? minAmount)
            || !TryParseAmount(tier.MaxAmount, out long? maxAmount))
        {
            return false;
        }

        return DiscountTier.ValidateBounds(
            minQuantity,
            maxQuantity,
            minCartons,
            maxCartons,
            minAmount,
            maxAmount,
            tier.MinDistinctProducts,
            tier.MaxDistinctProducts,
            products).IsSuccess;
    }

    public static bool TryReadProducts(
        DiscountTierInput tier,
        out IReadOnlyList<DiscountTierProductCondition> products)
    {
        if (tier.Products is { Count: > 0 })
        {
            products =
            [
                .. tier.Products.Select(item => new DiscountTierProductCondition(
                    item.ProductId,
                    item.MinQuantity,
                    item.MaxQuantity,
                    item.IsRequired))
            ];
            return products.Count > 0;
        }

        products = [];
        return false;
    }

    private static bool TryParseWhole(string? text, out int? value)
    {
        value = null;
        if (!DiscountQuantityText.TryParse(text, carton: false, out decimal? parsed))
        {
            return false;
        }

        if (parsed is null)
        {
            return true;
        }

        if (parsed != decimal.Truncate(parsed.Value) || parsed > int.MaxValue)
        {
            return false;
        }

        value = (int)parsed.Value;
        return true;
    }

    private static bool TryParseCarton(string? text, out decimal? value) =>
        DiscountQuantityText.TryParse(text, carton: true, out value);

    private static bool TryParseAmount(string? text, out long? value)
    {
        value = null;
        if (!DiscountQuantityText.TryParse(text, carton: false, out decimal? parsed))
        {
            return false;
        }

        if (parsed is null)
        {
            return true;
        }

        if (parsed != decimal.Truncate(parsed.Value) || parsed > long.MaxValue)
        {
            return false;
        }

        value = (long)parsed.Value;
        return true;
    }
}

public sealed record DiscountProductAdminResponse(Guid Id, string Name, int Quantity);

public sealed record DiscountVendorAdminResponse(Guid Id, string Name);

public sealed record DiscountCategoryAdminResponse(Guid Id, string Name);
