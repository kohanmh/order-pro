using OrderPro.BuildingBlocks.Application.Composition;
using static OrderPro.Modules.Engagement.Application.Discounts.PublicApi.EngagementQuoteMapping;
using OrderPro.Modules.Engagement.Application.Discounts.Queries;
using OrderPro.Modules.Engagement.Domain.DiscountReservations;
using MediatR;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.PreviewProductPrices;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.TransitionDiscountReservation;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.ReserveDiscounts;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.PriceCart;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.QuoteDiscounts;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAmazingProductCandidates;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.PublicApi;

namespace OrderPro.Modules.Engagement.Application.Discounts.PublicApi;

[ModulePublicApi(typeof(IEngagementPricingApi))]
internal sealed class EngagementPricingApi(ISender sender, IDateTimeProvider clock,
    ILogger<EngagementPricingApi> logger) : IEngagementPricingApi
{
    public async Task<IReadOnlyList<EngagementPricePreviewResult>> PreviewProductPricesAsync(
        IReadOnlyList<EngagementPricePreviewItem> items,
        Guid? customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        Guid? vendorId = null,
        CancellationToken cancellationToken = default)
    {
        if (items is null || items.Count == 0)
        {
            return [];
        }

        // Catalog list prices are IRR Rial amounts. Engagement treats unitPriceMinorUnits
        // in that same scale — do not ×100 here.
        Result<IReadOnlyList<ProductPricePreviewItemResponse>> result = await sender.Send(
            new PreviewProductPricesQuery(
                [
                    .. items.Select(item => new PreviewProductPriceItem(
                        item.ProductId,
                        (long)Math.Round(item.UnitPrice, MidpointRounding.AwayFromZero),
                        item.Quantity,
                        item.PiecesPerCarton,
                        item.CategoryIds ?? [],
                        item.VendorId))
                ],
                customerId,
                customerCategoryIds ?? [],
                storeCategoryIds ?? [],
                vendorId),
            cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "EngagementApi PreviewProductPricesAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return [];
        }

        return MapPreview(result.Value);
    }

    public async Task<EngagementPricePreviewBatch> TryPreviewProductPricesAsync(
        IReadOnlyList<EngagementPricePreviewItem> items,
        Guid? customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        Guid? vendorId = null,
        CancellationToken cancellationToken = default)
    {
        if (items is null || items.Count == 0)
        {
            return new EngagementPricePreviewBatch(true, []);
        }

        Result<IReadOnlyList<ProductPricePreviewItemResponse>> result = await sender.Send(
            new PreviewProductPricesQuery(
                [
                    .. items.Select(item => new PreviewProductPriceItem(
                        item.ProductId,
                        (long)Math.Round(item.UnitPrice, MidpointRounding.AwayFromZero),
                        item.Quantity,
                        item.PiecesPerCarton,
                        item.CategoryIds ?? [],
                        item.VendorId))
                ],
                customerId,
                customerCategoryIds ?? [],
                storeCategoryIds ?? [],
                vendorId),
            cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "EngagementApi TryPreviewProductPricesAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return new EngagementPricePreviewBatch(false, []);
        }

        return new EngagementPricePreviewBatch(true, MapPreview(result.Value));
    }

    private static EngagementPricePreviewResult[] MapPreview(
        IReadOnlyList<ProductPricePreviewItemResponse> items) =>
        [
            .. items.Select(item => new EngagementPricePreviewResult(
                item.ProductId,
                item.HasDiscount,
                item.FinalPriceMinorUnits,
                item.DiscountPercent,
                item.MaxMarginPercent > 0 ? item.MaxMarginPercent : item.DiscountPercent,
                item.HasTimedDiscount,
                item.LineDiscountAmountMinorUnits))
        ];

    public async Task<EngagementCartPricingResult> PriceCartAsync(
        Guid? customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        IReadOnlyList<string> couponCodes,
        IReadOnlyList<EngagementCartPriceLine> previewLines,
        IReadOnlyList<EngagementCartPriceLine> quoteLines,
        Guid? paymentMethodId = null,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<EngagementCartPriceLine> previews = previewLines ?? [];
        if (previews.Count == 0)
        {
            return new EngagementCartPricingResult(true, [], null);
        }

        bool quoteRequested = customerId is not null
            && customerId != Guid.Empty
            && quoteLines is { Count: > 0 };
        Result<PriceCartResponse> result = await sender.Send(
            new PriceCartQuery(
                [.. previews.Select(ToPreviewItem)],
                quoteRequested
                    ? new QuoteDiscountsInput(
                        customerId,
                        customerCategoryIds ?? [],
                        storeCategoryIds ?? [],
                        paymentMethodId,
                        couponCodes ?? [],
                        [.. quoteLines.Select(ToQuoteLine)])
                    : null,
                customerId,
                customerCategoryIds ?? [],
                storeCategoryIds ?? [],
                couponCodes ?? []),
            cancellationToken);
        if (result.IsFailure)
        {
            LogPricingFailure("PriceCart", result.Error.Code);
            return new EngagementCartPricingResult(false, [], null);
        }

        return new EngagementCartPricingResult(
            true,
            MapPreviews(result.Value.Previews),
            MapQuote(result.Value.Quote));
    }

    public async Task<EngagementCartPricingResult> PreviewCartPricesAsync(
        Guid? customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        IReadOnlyList<EngagementCartPriceLine> lines,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<EngagementCartPriceLine> previews = lines ?? [];
        if (previews.Count == 0)
        {
            return new EngagementCartPricingResult(true, [], null);
        }

        Result<IReadOnlyList<ProductPricePreviewItemResponse>> result = await sender.Send(
            new PreviewProductPricesQuery(
                [.. previews.Select(ToPreviewItem)],
                customerId,
                customerCategoryIds ?? [],
                storeCategoryIds ?? [],
                null),
            cancellationToken);
        if (result.IsFailure)
        {
            LogPricingFailure("PreviewCart", result.Error.Code);
            return new EngagementCartPricingResult(false, [], null);
        }

        return new EngagementCartPricingResult(true, MapPreviews(result.Value), null);
    }

    public async Task<EngagementCartPricingResult> QuoteCartAsync(
        Guid customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        IReadOnlyList<string> couponCodes,
        IReadOnlyList<EngagementCartPriceLine> lines,
        Guid? paymentMethodId = null,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<EngagementCartPriceLine> quoteLines = lines ?? [];
        if (customerId == Guid.Empty || quoteLines.Count == 0)
        {
            return new EngagementCartPricingResult(true, [], null);
        }

        Result<DiscountQuoteResponse> result = await sender.Send(
            new QuoteDiscountsQuery(new QuoteDiscountsInput(
                customerId,
                customerCategoryIds ?? [],
                storeCategoryIds ?? [],
                paymentMethodId,
                couponCodes ?? [],
                [.. quoteLines.Select(ToQuoteLine)])),
            cancellationToken);
        if (result.IsFailure)
        {
            LogPricingFailure("QuoteCart", result.Error.Code);
            return new EngagementCartPricingResult(false, [], null);
        }

        return new EngagementCartPricingResult(true, [], MapQuote(result.Value));
    }

    public async Task<EngagementAmazingCandidatesResult> GetAmazingProductCandidatesAsync(
        Guid customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        IReadOnlyList<string> couponCodes,
        Guid? storeId = null,
        Guid? vendorBranchId = null,
        int page = 1,
        int pageSize = 100,
        CancellationToken cancellationToken = default)
    {
        if (customerId == Guid.Empty)
        {
            return EngagementAmazingCandidatesResult.Failed();
        }

        Result<AmazingProductCandidatesResponse> result = await sender.Send(
            new GetAmazingProductCandidatesQuery(
                customerId,
                customerCategoryIds ?? [],
                storeCategoryIds ?? [],
                couponCodes ?? [],
                storeId,
                page,
                pageSize,
                VendorBranchId: vendorBranchId),
            cancellationToken);
        if (result.IsFailure)
        {
            LogPricingFailure("GetAmazingProductCandidates", result.Error.Code);
            return EngagementAmazingCandidatesResult.Failed();
        }

        AmazingProductCandidatesResponse body = result.Value;
        return new EngagementAmazingCandidatesResult(
            true,
            body.ProductIds ?? [],
            [
                .. (body.ComboCandidates ?? []).Select(candidate => new EngagementComboCandidate(
                    candidate.DiscountId,
                    candidate.Name,
                    [
                        .. candidate.Products.Select(product =>
                            new EngagementComboProductRequirement(
                                product.ProductId, product.Quantity, product.IsRequired, product.IsExact))
                    ],
                    candidate.MinimumDistinctProducts,
                    candidate.MaximumDistinctProducts))
            ],
            [
                .. (body.CartonVolumeCandidates ?? []).Select(MapVolumeCandidate)
            ],
            [
                .. (body.PieceVolumeCandidates ?? []).Select(MapVolumeCandidate)
            ],
            [
                .. (body.RialVolumeCandidates ?? []).Select(MapVolumeCandidate)
            ]);
    }

    public async Task<EngagementQuoteAlternativesResult> QuoteCartAlternativesAsync(
        Guid customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        IReadOnlyList<string> couponCodes,
        IReadOnlyList<EngagementQuoteAlternative> alternatives,
        Guid? paymentMethodId = null,
        CancellationToken cancellationToken = default)
    {
        return await QuoteCartAlternativesAtAsync(
            customerId,
            customerCategoryIds,
            storeCategoryIds,
            couponCodes,
            alternatives,
            clock.UtcNow,
            paymentMethodId,
            cancellationToken);
    }

    public async Task<EngagementQuoteAlternativesResult> QuoteCartAlternativesAtAsync(
        Guid customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        IReadOnlyList<string> couponCodes,
        IReadOnlyList<EngagementQuoteAlternative> alternatives,
        DateTime evaluationTimeUtc,
        Guid? paymentMethodId = null,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<EngagementQuoteAlternative> items = alternatives ?? [];
        if (customerId == Guid.Empty || items.Count == 0)
        {
            return EngagementQuoteAlternativesResult.Failed(
                "Discounts.InvalidQuoteSize",
                items.Count == 0 ? "EmptyAlternatives" : "EmptyCustomerId");
        }

        DiscountQuoteAlternative[] mapped =
        [
            .. items.Select(item => new DiscountQuoteAlternative(
                item.Key,
                new QuoteDiscountsInput(
                    customerId,
                    customerCategoryIds ?? [],
                    storeCategoryIds ?? [],
                    paymentMethodId,
                    couponCodes ?? [],
                    [.. (item.Lines ?? []).Select(ToQuoteLine)])))
        ];

        Result<IReadOnlyList<DiscountQuoteAlternativeResponse>> result = await sender.Send(
            new QuoteDiscountAlternativesQuery(mapped, evaluationTimeUtc),
            cancellationToken);
        if (result.IsFailure)
        {
            string? failureReason = DiscountQuoteSizeGuard.ValidateAlternatives(mapped);
            LogPricingFailure("QuoteCartAlternatives", result.Error.Code, failureReason);
            return EngagementQuoteAlternativesResult.Failed(result.Error.Code, failureReason);
        }

        return new EngagementQuoteAlternativesResult(
            true,
            [
                .. result.Value.Select(item => new EngagementQuoteAlternativeResult(
                    item.Key,
                    MapQuote(item.Quote)!))
            ]);
    }

    private void LogPricingFailure(string operation, string errorCode, string? failureReason = null)
    {
        if (logger.IsEnabled(LogLevel.Error))
        {
            logger.LogError(
                "EngagementApi {Operation} failed: {ErrorCode} Reason={FailureReason}",
                operation,
                errorCode,
                failureReason);
        }
    }

    private static PreviewProductPriceItem ToPreviewItem(EngagementCartPriceLine line) =>
        new(
            line.ProductId,
            line.UnitPriceMinorUnits,
            line.Quantity,
            line.PiecesPerCarton,
            line.CategoryIds ?? [],
            line.VendorId,
            line.ItemId,
            line.CorrelationId);

    private static EngagementCartPricePreview[] MapPreviews(
        IReadOnlyList<ProductPricePreviewItemResponse> previews) =>
        [
            .. previews.Select(item => new EngagementCartPricePreview(
                item.ProductId,
                item.DiscountPercent,
                item.SuggestedQuantity,
                item.ItemId,
                item.LineDiscountAmountMinorUnits,
                item.FinalPriceMinorUnits,
                item.MaxMarginPercent > 0 ? item.MaxMarginPercent : item.DiscountPercent,
                item.Quantity,
                item.CorrelationId))
        ];

    private static EngagementCartQuote? MapQuote(DiscountQuoteResponse? quote) =>
        quote is null
            ? null
            : new EngagementCartQuote(
                quote.SubtotalMinorUnits,
                quote.DiscountMinorUnits,
                quote.TotalMinorUnits,
                [
                    .. quote.Applied.Select(applied => new EngagementAppliedCartDiscount(
                        applied.DiscountId,
                        applied.Name,
                        applied.Code,
                        applied.AmountMinorUnits,
                        applied.ReservedQuantity,
                        [
                            .. applied.Allocations.Select(allocation =>
                                new EngagementCartDiscountAllocation(
                                    allocation.ItemId,
                                    allocation.AmountMinorUnits))
                        ],
                        applied.AppliedTierPercent,
                        applied.AppliedTierFixedAmountMinorUnits))
                ])
            {
                VolumeRewards =
                [
                    .. quote.VolumeRewards.Select(reward => new EngagementVolumeReward(
                        reward.DiscountId,
                        reward.VendorId,
                        reward.TierId,
                        reward.Basis,
                        reward.RewardKind,
                        reward.Percent,
                        reward.FixedAmountMinorUnits,
                        reward.GiftOptions.Select(option => new EngagementVolumeGiftOption(
                            option.OptionId,
                            option.Items.Select(item => new EngagementVolumeGiftItem(item.ProductId, item.Quantity, item.Unit)).ToArray()))
                            .ToArray(),
                        reward.Name,
                        reward.TierMinimum,
                        reward.TierOrder,
                        reward.MinDistinctProducts,
                        reward.MaxDistinctProducts,
                        reward.ActualDistinctProducts))
                ]
            };
    private static EngagementCartonVolumeCandidate MapVolumeCandidate(
        AmazingCartonVolumeCandidateResponse candidate) =>
        new(
            candidate.DiscountId,
            candidate.Name,
            candidate.ProductIds ?? [],
            [
                .. candidate.Tiers.Select(tier => new EngagementCartonVolumeTier(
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
                        : [.. tier.Products.Select(product => new EngagementCartonVolumeTierProduct(
                            product.ProductId,
                            product.MinQuantity,
                            product.MaxQuantity,
                            product.IsRequired))]))
            ],
            candidate.IsPercentReward);
}
