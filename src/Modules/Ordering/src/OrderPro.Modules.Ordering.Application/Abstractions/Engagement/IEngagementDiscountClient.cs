namespace OrderPro.Modules.Ordering.Application.Abstractions.Engagement;

public sealed record DiscountQuoteLine(
    Guid ItemId,
    Guid ProductId,
    Guid? VendorId,
    int Quantity,
    long UnitPriceMinorUnits,
    int PiecesPerCarton,
    IReadOnlyList<Guid> CategoryIds,
    Guid? VendorBranchId = null);

public sealed record DiscountAllocation(Guid ItemId, long AmountMinorUnits);

public sealed record AppliedCheckoutDiscount(
    Guid DiscountId,
    string Name,
    string Code,
    long AmountMinorUnits,
    int ReservedQuantity,
    IReadOnlyList<DiscountAllocation> Allocations,
    decimal? AppliedTierPercent = null,
    long? AppliedTierFixedAmountMinorUnits = null);

public sealed record CheckoutVolumeGiftItem(Guid ProductId, int Quantity, string Unit);

public sealed record CheckoutVolumeGiftOption(Guid OptionId, IReadOnlyList<CheckoutVolumeGiftItem> Items);

public sealed record CheckoutVolumeReward(
    Guid DiscountId,
    Guid? VendorId,
    Guid TierId,
    string Basis,
    string RewardKind,
    decimal? Percent,
    long? FixedAmountMinorUnits,
    IReadOnlyList<CheckoutVolumeGiftOption> GiftOptions,
    string Name = "",
    decimal? TierMinimum = null,
    int TierOrder = 0,
    int? MinDistinctProducts = null,
    int? MaxDistinctProducts = null,
    int ActualDistinctProducts = 0);

public sealed record CheckoutDiscountQuote(
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TotalMinorUnits,
    IReadOnlyList<AppliedCheckoutDiscount> Applied)
{
    public IReadOnlyList<CheckoutVolumeReward> VolumeRewards { get; init; } = [];
}

public sealed record DiscountQuoteAlternative(
    Guid Key,
    IReadOnlyList<DiscountQuoteLine> Lines);

public sealed record DiscountQuoteAlternativeResult(
    Guid Key,
    CheckoutDiscountQuote Quote);

public sealed record CheckoutDiscountReservation(
    Guid ReservationId,
    Guid OrderId,
    string State,
    DateTime ExpiresAtUtc,
    bool Replayed,
    CheckoutDiscountQuote Quote);

public sealed record CartPricePreviewLine(
    Guid ProductId,
    long UnitPriceMinorUnits,
    int Quantity,
    int PiecesPerCarton,
    IReadOnlyList<Guid> CategoryIds,
    Guid? VendorId,
    Guid ItemId = default,
    Guid CorrelationId = default);

public sealed record CartPricingBundle(
    IReadOnlyList<CartPricePreviewResult> Previews,
    CheckoutDiscountQuote? Quote);

public sealed record CartPricePreviewResult(
    Guid ProductId,
    decimal DiscountPercent,
    int SuggestedQuantity = 0,
    Guid ItemId = default,
    long LineDiscountAmountMinorUnits = 0,
    long FinalPriceMinorUnits = 0,
    decimal MaxMarginPercent = 0,
    int Quantity = 0,
    Guid CorrelationId = default);

public sealed record DiscountComboProductRequirement(
    Guid ProductId, int Quantity, bool IsRequired = true, bool IsExact = true);

public sealed record DiscountComboCandidate(
    Guid DiscountId,
    string Name,
    IReadOnlyList<DiscountComboProductRequirement> Products,
    int? MinimumDistinctProducts = null,
    int? MaximumDistinctProducts = null);

public sealed record DiscountCartonVolumeTier(
    decimal? MinQuantity,
    decimal? MaxQuantity,
    decimal MinAmount,
    decimal Value,
    IReadOnlyList<Guid>? ProductIds = null,
    string? CalculationBasis = null,
    int TierOrder = 0,
    string? RewardKind = null,
    Guid TierId = default,
    int? MinDistinctProducts = null,
    int? MaxDistinctProducts = null,
    decimal? MinCartons = null,
    decimal? MaxCartons = null,
    decimal? MaxAmount = null,
    byte RewardScope = 0,
    IReadOnlyList<DiscountCartonVolumeTierProduct>? Products = null);

public sealed record DiscountCartonVolumeTierProduct(
    Guid ProductId,
    int? MinQuantity,
    int? MaxQuantity,
    bool IsRequired);

public sealed record DiscountCartonVolumeCandidate(
    Guid DiscountId,
    string Name,
    IReadOnlyList<Guid> ProductIds,
    IReadOnlyList<DiscountCartonVolumeTier> Tiers,
    bool IsPercentReward = true);

public sealed record DiscountProductCandidates(
    IReadOnlyList<Guid> ProductIds,
    IReadOnlyList<DiscountComboCandidate> ComboCandidates,
    IReadOnlyList<DiscountCartonVolumeCandidate>? CartonVolumeCandidates = null,
    IReadOnlyList<DiscountCartonVolumeCandidate>? PieceVolumeCandidates = null,
    IReadOnlyList<DiscountCartonVolumeCandidate>? RialVolumeCandidates = null)
{
    public IReadOnlyList<DiscountCartonVolumeCandidate> EffectiveCartonVolumeCandidates =>
        CartonVolumeCandidates ?? [];

    public IReadOnlyList<DiscountCartonVolumeCandidate> EffectivePieceVolumeCandidates =>
        PieceVolumeCandidates ?? [];

    public IReadOnlyList<DiscountCartonVolumeCandidate> EffectiveRialVolumeCandidates =>
        RialVolumeCandidates ?? [];
}

public interface IEngagementDiscountClient
{
    Task<Result<DiscountProductCandidates>> GetProductCandidatesAsync(
        Guid customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        string bearer,
        CancellationToken cancellationToken,
        IReadOnlyList<string>? couponCodes = null,
        Guid? storeId = null);

    Task<Result<DiscountProductCandidates>> GetProductCandidatesForBranchAsync(
        Guid customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        string bearer,
        Guid storeId,
        Guid vendorBranchId,
        CancellationToken cancellationToken,
        IReadOnlyList<string>? couponCodes = null) =>
        Task.FromResult(Result.Failure<DiscountProductCandidates>(
            Error.Problem("Ordering.BranchDiscountCandidatesUnavailable",
                "Branch-scoped discount candidates are not available.")));

    Task<Result<CartPricingBundle>> PriceCartAsync(
        Guid? customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        IReadOnlyList<string> coupons,
        IReadOnlyList<CartPricePreviewLine> previewLines,
        IReadOnlyList<DiscountQuoteLine> quoteLines,
        string bearer,
        CancellationToken cancellationToken,
        Guid? paymentMethodId = null,
        Guid? storeId = null) =>
        Task.FromResult(Result.Failure<CartPricingBundle>(
            Error.Problem("Ordering.CartPricingUnavailable", "Combined cart pricing is not available.")));

    Task<Result<IReadOnlyList<CartPricePreviewResult>>> PreviewPricesAsync(
        Guid? customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        IReadOnlyList<CartPricePreviewLine> lines,
        string bearer,
        CancellationToken cancellationToken,
        IReadOnlyList<string>? couponCodes = null,
        Guid? storeId = null);

    Task<Result<CheckoutDiscountQuote>> QuoteAsync(
        Guid customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        IReadOnlyList<string> coupons,
        IReadOnlyList<DiscountQuoteLine> lines,
        string bearer,
        CancellationToken cancellationToken,
        Guid? paymentMethodId = null);

    Task<Result<IReadOnlyList<DiscountQuoteAlternativeResult>>> QuoteAlternativesAsync(
        Guid customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        IReadOnlyList<string> coupons,
        IReadOnlyList<DiscountQuoteAlternative> alternatives,
        string bearer,
        CancellationToken cancellationToken,
        Guid? paymentMethodId = null);

    Task<Result<CheckoutDiscountReservation>> ReserveAsync(
        Guid orderId,
        Guid customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        Guid paymentMethodId,
        IReadOnlyList<string> coupons,
        IReadOnlyList<DiscountQuoteLine> lines,
        string bearer,
        CancellationToken cancellationToken);

    Task<Result> ReleaseAsync(
        Guid reservationId,
        Guid orderId,
        string bearer,
        CancellationToken cancellationToken);

    Task<Result> CommitAsync(
        Guid reservationId,
        Guid orderId,
        string bearer,
        CancellationToken cancellationToken);
}
