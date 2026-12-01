using OrderPro.Modules.Engagement.Domain.Discounts;
using System.Data.Common;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.QuoteDiscounts;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.PreviewProductPrices;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.PriceCart;

internal sealed class PriceCartQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider,
    ILogger<PriceCartQueryHandler> logger)
    : IQueryHandler<PriceCartQuery, PriceCartResponse>
{
    public async Task<Result<PriceCartResponse>> Handle(
        PriceCartQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<PreviewProductPriceItem> items = request.PreviewItems ?? [];
        if (items.Count > 500
            || items.Any(item => item.ProductId == Guid.Empty
                || item.UnitPriceMinorUnits < 0
                || item.Quantity <= 0
                || item.PiecesPerCarton <= 0))
        {
            return Result.Failure<PriceCartResponse>(DiscountErrors.InvalidPreview);
        }

        DateTime now = dateTimeProvider.UtcNow;
        var load = Stopwatch.StartNew();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        IReadOnlyList<DiscountCandidate> loaded =
            await DiscountSchemeLoader.LoadRunningAsync(connection, now, excludeRequiresCode: false);
        load.Stop();
        HashSet<string> couponCodes = CouponCodePolicy.Normalize(request.CouponCodes);
        DiscountCandidate[] previewCandidates = loaded
            .Where(candidate => CouponCodePolicy.IsAvailable(candidate, couponCodes))
            .ToArray();
        var audience = new DiscountAudience(
            request.CustomerId,
            (request.CustomerCategoryIds ?? []).ToHashSet(),
            (request.StoreCategoryIds ?? []).ToHashSet(),
            null,
            couponCodes.ToArray());

        var evaluate = Stopwatch.StartNew();
        var previews = new List<ProductPricePreviewItemResponse>(items.Count);
        foreach (PreviewProductPriceItem item in items)
        {
            Result<ProductPricePreview> preview = ProductPricePreviewPolicy.Preview(
                item.ProductId,
                item.UnitPriceMinorUnits,
                item.Quantity,
                item.PiecesPerCarton,
                (item.CategoryIds ?? []).ToHashSet(),
                audience,
                previewCandidates,
                now,
                item.VendorId);
            if (preview.IsFailure)
            {
                return Result.Failure<PriceCartResponse>(preview.Error);
            }

            ProductPricePreview value = preview.Value;
            previews.Add(new ProductPricePreviewItemResponse(
                item.ProductId,
                value.HasDiscount,
                value.OriginalPriceMinorUnits,
                value.FinalPriceMinorUnits,
                value.DiscountAmountMinorUnits,
                value.DiscountPercent,
                value.Quantity,
                value.HasTimedDiscount,
                value.ExpiresAtUtc,
                value.AppliedDiscountNames,
                value.SuggestedQuantity,
                item.ItemId,
                value.LineDiscountAmountMinorUnits,
                value.MaxMarginPercent));
        }

        DiscountQuoteResponse? quote = null;
        if (request.Quote is not null && (request.Quote.Lines?.Count ?? 0) > 0)
        {
            Result<DiscountEvaluation> evaluation = DiscountQuoteEvaluator.Evaluate(now, request.Quote, loaded);
            if (evaluation.IsFailure)
            {
                return Result.Failure<PriceCartResponse>(evaluation.Error);
            }

            quote = DiscountQuoteMapper.ToResponse(evaluation.Value);
        }

        evaluate.Stop();
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "price-cart schemeLoads=1 previewLines={PreviewLines} quoteLines={QuoteLines} loadMs={LoadMs} evaluateMs={EvaluateMs} status=success",
                items.Count,
                request.Quote?.Lines?.Count ?? 0,
                load.ElapsedMilliseconds,
                evaluate.ElapsedMilliseconds);
        }

        return new PriceCartResponse(previews, quote);
    }
}
