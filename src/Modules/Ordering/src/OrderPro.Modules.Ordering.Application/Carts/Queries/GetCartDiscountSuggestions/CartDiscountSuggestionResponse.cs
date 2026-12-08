

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

public sealed record CartDiscountSuggestionResponse(
    Guid SuggestionId,
    Guid CartItemId,
    Guid VendorProductId,
    Guid ProductId,
    string ProductName,
    string ProductSku,
    Guid VendorId,
    Guid VendorBranchId,
    int CurrentQuantity,
    int TargetQuantity,
    int SuggestedQuantity,
    long UnitPriceMinorUnits,
    decimal DiscountPercent,
    long SavingsMinorUnits,
    long FinalPriceMinorUnits,
    long AdditionalSpendMinorUnits,
    long AdditionalPurchaseMinorUnits,
    int PiecesPerCarton,
    string CartRowVersion,
    IReadOnlyList<CartDiscountSuggestionBenefitResponse> Benefits,
    IReadOnlyList<CartDiscountSuggestionActionResponse> Actions,
    IReadOnlyList<CartDiscountSuggestionReasonResponse>? Reasons = null);

public static class CartDiscountSuggestionReasonTypes
{
    public const string IndependentDiscount = "independent_discount";
    public const string BasketCombo = "basket_combo";
    public const string CollectiveCondition = "collective_condition";
    public const string NextTier = "next_tier";
    public const string MinimumAmount = "minimum_amount";
    public const string Unknown = "unknown";
}

public sealed record CartDiscountSuggestionReasonResponse(
    string Type,
    Guid? DiscountId,
    string? DiscountName,
    IReadOnlyList<CartDiscountSuggestionReasonProductResponse> ExistingProducts,
    IReadOnlyList<CartDiscountSuggestionReasonProductResponse> RequiredProducts,
    IReadOnlyList<Guid> BenefitProductIds,
    decimal? CurrentCartonShare = null,
    decimal? TargetCartonShare = null,
    decimal? TierPercent = null,
    long? TierFixedAmountMinorUnits = null);

public sealed record CartDiscountSuggestionReasonProductResponse(
    Guid ProductId,
    string ProductName,
    int CurrentQuantity,
    int TargetQuantity);

public sealed record CartDiscountSuggestionBenefitResponse(
    Guid ProductId,
    string ProductName,
    decimal DiscountPercent,
    long DiscountAmountMinorUnits,
    IReadOnlyList<string> DiscountNames);

public sealed record CartDiscountSuggestionActionResponse(
    Guid ProductId,
    string ProductName,
    Guid VendorProductId,
    int CurrentQuantity,
    int TargetQuantity,
    int SuggestedQuantity);

/// <summary>
/// Page wrapper so callers can distinguish: a genuinely empty result
/// (<see cref="StatusOk"/>), existing cart lines that must be removed before
/// suggestions can be computed (<see cref="StatusBlocked"/>), and a temporary
/// dependency failure that may be retried (<see cref="StatusUnavailable"/>).
/// </summary>
public sealed record CartDiscountSuggestionsPageResponse(
    string Status,
    IReadOnlyList<CartDiscountSuggestionResponse> Suggestions,
    IReadOnlyList<CartDiscountSuggestionBlockedItemResponse> BlockedItems)
{
    public const string StatusOk = "ok";
    public const string StatusBlocked = "blocked";
    public const string StatusUnavailable = "unavailable";

    public static CartDiscountSuggestionsPageResponse Ok(
        IReadOnlyList<CartDiscountSuggestionResponse> suggestions) =>
        new(StatusOk, suggestions, []);

    public static CartDiscountSuggestionsPageResponse Blocked(
        IReadOnlyList<CartDiscountSuggestionBlockedItemResponse> blockedItems) =>
        new(StatusBlocked, [], blockedItems);

    public static CartDiscountSuggestionsPageResponse Unavailable() =>
        new(StatusUnavailable, [], []);
}

public sealed record CartDiscountSuggestionBlockedItemResponse(
    Guid CartItemId,
    Guid ProductId);
