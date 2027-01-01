using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

namespace OrderPro.Modules.Ordering.Application.Carts;

internal sealed class InProcessEngagementDiscountClient(IEngagementPricingApi engagement, IEngagementReservationApi? reservations = null) : IEngagementDiscountClient
{
    public async Task<Result<CartPricingBundle>> PriceCartAsync(
        Guid? customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        IReadOnlyList<string> coupons,
        IReadOnlyList<CartPricePreviewLine> previewLines,
        IReadOnlyList<DiscountQuoteLine> quoteLines,
        string bearer,
        CancellationToken cancellationToken,
        Guid? paymentMethodId = null,
        Guid? storeId = null)
    {
        EngagementCartPricingResult priced = await engagement.PriceCartAsync(
            customerId,
            customerCategories,
            storeCategories,
            coupons,
            [.. previewLines.Select(ToLine)],
            [.. quoteLines.Select(ToLine)],
            paymentMethodId,
            cancellationToken);
        return Map(priced);
    }

    public Task<Result<IReadOnlyList<CartPricePreviewResult>>> PreviewPricesAsync(
        Guid? customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        IReadOnlyList<CartPricePreviewLine> lines,
        string bearer,
        CancellationToken cancellationToken,
        IReadOnlyList<string>? couponCodes = null,
        Guid? storeId = null) =>
        DiscountSuggestionPreviewBatching.ExecuteAsync(
            lines,
            async (batch, ct) =>
            {
                EngagementCartPricingResult priced = await engagement.PreviewCartPricesAsync(
                    customerId,
                    customerCategories,
                    storeCategories,
                    [.. batch.Select(ToLine)],
                    ct);
                if (!priced.Succeeded)
                {
                    return Result.Failure<IReadOnlyList<CartPricePreviewResult>>(
                        OrderingErrors.DiscountQuoteFailed);
                }

                return Result.Success<IReadOnlyList<CartPricePreviewResult>>(MapPreviews(priced.Previews));
            },
            cancellationToken: cancellationToken);

    public async Task<Result<CheckoutDiscountQuote>> QuoteAsync(
        Guid customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        IReadOnlyList<string> coupons,
        IReadOnlyList<DiscountQuoteLine> lines,
        string bearer,
        CancellationToken cancellationToken,
        Guid? paymentMethodId = null)
    {
        EngagementCartPricingResult priced = await engagement.QuoteCartAsync(
            customerId,
            customerCategories,
            storeCategories,
            coupons,
            [.. lines.Select(ToLine)],
            paymentMethodId,
            cancellationToken);
        if (!priced.Succeeded || priced.Quote is null)
        {
            return Result.Failure<CheckoutDiscountQuote>(OrderingErrors.DiscountQuoteFailed);
        }

        return MapQuote(priced.Quote);
    }

    public async Task<Result<DiscountProductCandidates>> GetProductCandidatesAsync(
        Guid customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        string bearer,
        CancellationToken cancellationToken,
        IReadOnlyList<string>? couponCodes = null,
        Guid? storeId = null)
    {
        EngagementAmazingCandidatesResult loaded = await engagement.GetAmazingProductCandidatesAsync(
            customerId,
            customerCategories,
            storeCategories,
            couponCodes ?? [],
            storeId,
            vendorBranchId: null,
            page: 1,
            pageSize: 100,
            cancellationToken);
        return MapCandidates(loaded);
    }

    public async Task<Result<DiscountProductCandidates>> GetProductCandidatesForBranchAsync(
        Guid customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        string bearer,
        Guid storeId,
        Guid vendorBranchId,
        CancellationToken cancellationToken,
        IReadOnlyList<string>? couponCodes = null)
    {
        EngagementAmazingCandidatesResult loaded = await engagement.GetAmazingProductCandidatesAsync(
            customerId,
            customerCategories,
            storeCategories,
            couponCodes ?? [],
            storeId,
            vendorBranchId,
            page: 1,
            pageSize: 100,
            cancellationToken);
        return MapCandidates(loaded);
    }

    public async Task<Result<IReadOnlyList<DiscountQuoteAlternativeResult>>> QuoteAlternativesAsync(
        Guid customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        IReadOnlyList<string> coupons,
        IReadOnlyList<DiscountQuoteAlternative> alternatives,
        string bearer,
        CancellationToken cancellationToken,
        Guid? paymentMethodId = null)
    {
        EngagementQuoteAlternativesResult quoted = await engagement.QuoteCartAlternativesAsync(
            customerId,
            customerCategories,
            storeCategories,
            coupons,
            [
                .. alternatives.Select(alternative => new EngagementQuoteAlternative(
                    alternative.Key,
                    [.. alternative.Lines.Select(ToLine)]))
            ],
            paymentMethodId,
            cancellationToken);
        if (!quoted.Succeeded)
        {
            return Result.Failure<IReadOnlyList<DiscountQuoteAlternativeResult>>(
                OrderingErrors.DiscountQuoteFailed);
        }

        return Result.Success<IReadOnlyList<DiscountQuoteAlternativeResult>>(
        [
            .. quoted.Alternatives.Select(item => new DiscountQuoteAlternativeResult(
                item.Key,
                MapQuote(item.Quote)))
        ]);
    }

    private static Result<DiscountProductCandidates> MapCandidates(EngagementAmazingCandidatesResult loaded)
    {
        if (!loaded.Succeeded)
        {
            return Result.Failure<DiscountProductCandidates>(OrderingErrors.DiscountQuoteFailed);
        }

        return new DiscountProductCandidates(
            loaded.ProductIds,
            [
                .. loaded.ComboCandidates.Select(candidate => new DiscountComboCandidate(
                    candidate.DiscountId,
                    candidate.Name,
                    [
                        .. candidate.Products.Select(product =>
                            new DiscountComboProductRequirement(
                                product.ProductId, product.Quantity, product.IsRequired, product.IsExact))
                    ],
                    candidate.MinimumDistinctProducts,
                    candidate.MaximumDistinctProducts))
            ],
            [
                .. loaded.CartonVolumeCandidates.Select(MapVolumeCandidate)
            ],
            [
                .. (loaded.PieceVolumeCandidates ?? []).Select(MapVolumeCandidate)
            ],
            [
                .. (loaded.RialVolumeCandidates ?? []).Select(MapVolumeCandidate)
            ]);
    }

    private static DiscountCartonVolumeCandidate MapVolumeCandidate(
        EngagementCartonVolumeCandidate candidate) =>
        new(
            candidate.DiscountId,
            candidate.Name,
            candidate.ProductIds,
            [
                .. candidate.Tiers.Select(tier => new DiscountCartonVolumeTier(
                    tier.MinQuantity,
                    tier.MaxQuantity,
                    tier.MinAmount,
                    tier.Value,
                    tier.ProductIds,
                    tier.CalculationBasis,
                    tier.TierOrder,
                    tier.RewardKind,
                    tier.TierId,
                    tier.MinDistinctProducts,
                    tier.MaxDistinctProducts,
                    tier.MinCartons,
                    tier.MaxCartons,
                    tier.MaxAmount,
                    tier.RewardScope,
                    tier.Products is null
                        ? null
                        : [.. tier.Products.Select(product => new DiscountCartonVolumeTierProduct(
                            product.ProductId,
                            product.MinQuantity,
                            product.MaxQuantity,
                            product.IsRequired))]))
            ],
            candidate.IsPercentReward);

    public async Task<Result<CheckoutDiscountReservation>> ReserveAsync(
        Guid orderId,
        Guid customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        Guid paymentMethodId,
        IReadOnlyList<string> coupons,
        IReadOnlyList<DiscountQuoteLine> lines,
        string bearer,
        CancellationToken cancellationToken)
    {
        EngagementDiscountReservationResult reserved = await (reservations ?? throw new InvalidOperationException("Reservation contract required.")).ReserveDiscountsAsync(
            orderId,
            customerId,
            customerCategories,
            storeCategories,
            paymentMethodId,
            coupons,
            [.. lines.Select(ToLine)],
            cancellationToken);
        if (!reserved.Succeeded || reserved.Quote is null)
        {
            return Result.Failure<CheckoutDiscountReservation>(
                EngagementDiscountReservationErrors.Map(reserved.ErrorCode));
        }

        return new CheckoutDiscountReservation(
            reserved.ReservationId,
            reserved.OrderId,
            reserved.State,
            reserved.ExpiresAtUtc,
            reserved.Replayed,
            MapQuote(reserved.Quote));
    }

    public async Task<Result> ReleaseAsync(
        Guid reservationId,
        Guid orderId,
        string bearer,
        CancellationToken cancellationToken)
    {
        EngagementReservationCommitResult released = await (reservations ?? throw new InvalidOperationException("Reservation contract required.")).ReleaseReservationAsync(
            reservationId,
            orderId,
            cancellationToken);
        return released.Succeeded
            ? Result.Success()
            : Result.Failure(OrderingErrors.DiscountReleaseFailed);
    }

    public async Task<Result> CommitAsync(
        Guid reservationId,
        Guid orderId,
        string bearer,
        CancellationToken cancellationToken)
    {
        EngagementReservationCommitResult committed = await (reservations ?? throw new InvalidOperationException("Reservation contract required.")).CommitReservationAsync(
            reservationId,
            orderId,
            cancellationToken);
        return committed.Succeeded
            ? Result.Success()
            : Result.Failure(OrderingErrors.DiscountCommitFailed);
    }

    private static Result<CartPricingBundle> Map(EngagementCartPricingResult priced)
    {
        if (!priced.Succeeded)
        {
            return Result.Failure<CartPricingBundle>(OrderingErrors.DiscountQuoteFailed);
        }

        return new CartPricingBundle(MapPreviews(priced.Previews), priced.Quote is null ? null : MapQuote(priced.Quote));
    }

    private static CartPricePreviewResult[] MapPreviews(IReadOnlyList<EngagementCartPricePreview> previews) =>
        [
            .. previews.Select(item => new CartPricePreviewResult(
                item.ProductId,
                item.DiscountPercent,
                item.SuggestedQuantity,
                item.ItemId,
                item.LineDiscountAmountMinorUnits,
                item.FinalPriceMinorUnits,
                item.MaxMarginPercent,
                item.Quantity,
                item.CorrelationId))
        ];

    internal static CheckoutDiscountQuote MapQuote(EngagementCartQuote quote) =>
        new(
            quote.SubtotalMinorUnits,
            quote.DiscountMinorUnits,
            quote.TotalMinorUnits,
            [
                .. quote.Applied.Select(applied => new AppliedCheckoutDiscount(
                    applied.DiscountId,
                    applied.Name,
                    applied.Code,
                    applied.AmountMinorUnits,
                    applied.ReservedQuantity,
                    [
                        .. applied.Allocations.Select(allocation =>
                            new DiscountAllocation(allocation.ItemId, allocation.AmountMinorUnits))
                    ],
                    applied.AppliedTierPercent,
                    applied.AppliedTierFixedAmountMinorUnits))
            ])
        {
            VolumeRewards =
            [
                .. quote.VolumeRewards.Select(reward => new CheckoutVolumeReward(
                    reward.DiscountId, reward.VendorId, reward.TierId, reward.Basis, reward.RewardKind,
                    reward.Percent, reward.FixedAmountMinorUnits,
                    [.. reward.GiftOptions.Select(option => new CheckoutVolumeGiftOption(option.OptionId,
                        [.. option.Items.Select(item => new CheckoutVolumeGiftItem(item.ProductId, item.Quantity, item.Unit))]))],
                    reward.Name,
                    reward.TierMinimum,
                    reward.TierOrder,
                    reward.MinDistinctProducts,
                    reward.MaxDistinctProducts,
                    reward.ActualDistinctProducts))
            ]
        };

    private static EngagementCartPriceLine ToLine(CartPricePreviewLine line) =>
        new(
            line.ItemId,
            line.ProductId,
            line.VendorId,
            line.Quantity,
            line.UnitPriceMinorUnits,
            line.PiecesPerCarton,
            line.CategoryIds,
            CorrelationId: line.CorrelationId);

    private static EngagementCartPriceLine ToLine(DiscountQuoteLine line) =>
        new(
            line.ItemId,
            line.ProductId,
            line.VendorId,
            line.Quantity,
            line.UnitPriceMinorUnits,
            line.PiecesPerCarton,
            line.CategoryIds,
            line.VendorBranchId);
}
