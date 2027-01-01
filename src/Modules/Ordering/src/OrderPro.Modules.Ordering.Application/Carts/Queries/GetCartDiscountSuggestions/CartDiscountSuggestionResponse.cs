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
    IReadOnlyList<CartDiscountSuggestionReasonResponse>? Reasons = null,
    string SuggestionKind = CartDiscountSuggestionKinds.IndependentDiscount,
    long AdditionalPurchaseGrossMinorUnits = 0,
    long IncrementalSavingsGrossMinorUnits = 0,
    long CartPayableDeltaGrossMinorUnits = 0,
    long ExistingLinesIncrementalSavingsGrossMinorUnits = 0,
    long NewItemsDiscountGrossMinorUnits = 0,
    bool AmountsIncludeTax = false,
    bool RequiresCartResolution = false,
    long CurrentSubtotalMinorUnits = 0,
    long ProposedSubtotalMinorUnits = 0,
    long CurrentDiscountMinorUnits = 0,
    long ProposedDiscountMinorUnits = 0,
    long IncrementalDiscountMinorUnits = 0,
    long CurrentPayableMinorUnits = 0,
    long ProposedPayableMinorUnits = 0,
    long AdditionalPayableMinorUnits = 0,
    long CurrentTaxMinorUnits = 0,
    long ProposedTaxMinorUnits = 0,
    long AdditionalTaxMinorUnits = 0,
    string Currency = "IRR");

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
    long? TierFixedAmountMinorUnits = null,
    Guid? TierId = null,
    string? CalculationBasis = null,
    string? RewardKind = null,
    int? CurrentDistinctProducts = null,
    int? MinDistinctProducts = null,
    int? MaxDistinctProducts = null,
    int? MissingDistinctProducts = null);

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
/// Page wrapper so callers can distinguish: a successful result
/// (<see cref="StatusOk"/>, possibly empty), blocked cart lines that need a
/// customer action (<see cref="StatusBlocked"/>), a mixed page that still
/// returns valid suggestions (<see cref="StatusPartial"/>), and a temporary
/// dependency failure that may be retried (<see cref="StatusUnavailable"/>).
/// <see cref="FailedVendorBranchIds"/> stays empty for a single-branch response.
/// A multi-branch page lists siblings that were unavailable or failed while
/// healthy branches are still returned.
/// </summary>
public sealed record CartDiscountSuggestionsPageResponse(
    string Status,
    IReadOnlyList<CartDiscountSuggestionResponse> Suggestions,
    IReadOnlyList<CartDiscountSuggestionBlockedItemResponse> BlockedItems,
    IReadOnlyList<Guid>? FailedVendorBranchIds = null)
{
    public const string StatusOk = "ok";
    public const string StatusEmpty = "empty";
    public const string StatusBlocked = "blocked";
    public const string StatusUnavailable = "unavailable";
    public const string StatusPartial = "partial";

    public IReadOnlyList<Guid> FailedVendorBranchIds { get; init; } =
        FailedVendorBranchIds is { Count: > 0 } ? FailedVendorBranchIds : [];

    public static CartDiscountSuggestionsPageResponse Ok(
        IReadOnlyList<CartDiscountSuggestionResponse> suggestions,
        IReadOnlyList<Guid>? failedVendorBranchIds = null,
        IReadOnlyList<CartDiscountSuggestionBlockedItemResponse>? blockedItems = null) =>
        blockedItems is { Count: > 0 }
            ? Complete(suggestions, blockedItems, failedVendorBranchIds)
            : new(StatusOk, suggestions, [], failedVendorBranchIds);

    public static CartDiscountSuggestionsPageResponse Empty(
        IReadOnlyList<Guid>? failedVendorBranchIds = null) =>
        new(StatusEmpty, [], [], failedVendorBranchIds);

    public static CartDiscountSuggestionsPageResponse Blocked(
        IReadOnlyList<CartDiscountSuggestionBlockedItemResponse> blockedItems,
        IReadOnlyList<Guid>? failedVendorBranchIds = null) =>
        new(StatusBlocked, [], blockedItems, failedVendorBranchIds);

    public static CartDiscountSuggestionsPageResponse Unavailable(
        IReadOnlyList<Guid>? failedVendorBranchIds = null) =>
        new(StatusUnavailable, [], [], failedVendorBranchIds);

    public static CartDiscountSuggestionsPageResponse Complete(
        IReadOnlyList<CartDiscountSuggestionResponse> suggestions,
        IReadOnlyList<CartDiscountSuggestionBlockedItemResponse> blockedItems,
        IReadOnlyList<Guid>? failedVendorBranchIds = null)
    {
        bool hasBlocked = blockedItems.Count > 0;
        if (hasBlocked && suggestions.Count == 0)
        {
            return Blocked(blockedItems, failedVendorBranchIds);
        }

        if (hasBlocked)
        {
            return new(StatusPartial, suggestions, blockedItems, failedVendorBranchIds);
        }

        string status = suggestions.Count == 0 ? StatusEmpty : StatusOk;
        return new(status, suggestions, blockedItems, failedVendorBranchIds);
    }
}

public sealed record CartDiscountSuggestionBlockedItemResponse(
    Guid CartItemId,
    Guid ProductId,
    string Reason = CartDiscountSuggestionBlockedReasons.ProductNotAllowed,
    string? Message = null);
