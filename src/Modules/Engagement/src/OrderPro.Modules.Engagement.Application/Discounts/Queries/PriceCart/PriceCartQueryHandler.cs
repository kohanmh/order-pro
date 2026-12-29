using OrderPro.Modules.Engagement.Domain.Discounts;
using System.Data.Common;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.QuoteDiscounts;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.PreviewProductPrices;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.PriceCart;

internal sealed class PriceCartQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider,
    ICustomerApi customerApi,
    ILogger<PriceCartQueryHandler> logger)
    : IQueryHandler<PriceCartQuery, PriceCartResponse>
{
    public async Task<Result<PriceCartResponse>> Handle(
        PriceCartQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<PreviewProductPriceItem> items = request.PreviewItems ?? [];
        // PiecesPerCarton = 0 means "packaging unknown": previews still price the line,
        // and carton-unit schemes simply never qualify that product.
        if (items.Count > 500
            || items.Any(item => item.ProductId == Guid.Empty
                || item.UnitPriceMinorUnits < 0
                || item.Quantity <= 0
                || item.PiecesPerCarton < 0))
        {
            return Result.Failure<PriceCartResponse>(DiscountErrors.InvalidPreview);
        }

        IReadOnlyList<Guid> customerCategoryIds = request.CustomerCategoryIds ?? [];
        IReadOnlyList<Guid> storeCategoryIds = request.StoreCategoryIds ?? [];
        if (request.ResolveAudienceFromServer && request.CustomerId is Guid previewCustomer && previewCustomer != Guid.Empty)
        {
            Result<(IReadOnlyList<Guid> CustomerCategoryIds, IReadOnlyList<Guid> StoreCategoryIds)> resolvedAudience =
                await ServerDiscountAudience.ResolveAsync(
                    customerApi,
                    request.UserId,
                    previewCustomer,
                    request.StoreId,
                    cancellationToken);
            if (resolvedAudience.IsFailure)
            {
                return Result.Failure<PriceCartResponse>(resolvedAudience.Error);
            }

            customerCategoryIds = resolvedAudience.Value.CustomerCategoryIds;
            storeCategoryIds = resolvedAudience.Value.StoreCategoryIds;
        }

        DateTime now = dateTimeProvider.UtcNow;
        var connect = Stopwatch.StartNew();
        DiscountSchemeLoadTelemetry.Begin();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        connect.Stop();
        var load = Stopwatch.StartNew();
        IReadOnlyList<DiscountCandidate> loaded =
            await DiscountSchemeLoader.LoadRunningAsync(
                connection,
                now,
                excludeRequiresCode: false,
                scope: new DiscountSchemeScope(
                    ProductIds:
                    [
                        .. items.Select(item => item.ProductId),
                        .. (request.Quote?.Lines ?? []).Select(line => line.ProductId)
                    ],
                    CategoryIds:
                    [
                        .. items.SelectMany(item => item.CategoryIds ?? []),
                        .. (request.Quote?.Lines ?? []).SelectMany(line => line.CategoryIds ?? [])
                    ],
                    CustomerId: request.CustomerId,
                    CustomerCategoryIds: customerCategoryIds,
                    StoreCategoryIds: storeCategoryIds,
                    VendorIds:
                    [
                        .. items.Select(item => item.VendorId ?? Guid.Empty),
                        .. (request.Quote?.Lines ?? []).Select(line => line.VendorId ?? Guid.Empty)
                    ],
                    FilterAudienceCategories: true),
                cancellationToken: cancellationToken);
        load.Stop();
        if (DiscountSchemeLoadTelemetry.Current?.SkippedInvalidVolumeSchemeCount > 0)
        {
            DiscountSchemeLoadTelemetry.End();
            return Result.Failure<PriceCartResponse>(DiscountErrors.InvalidVolumeScheme);
        }
        var telemetrySnapshot = DiscountSchemeLoadTelemetry.Snapshot();
        DiscountSchemeLoadTelemetry.End();
        cancellationToken.ThrowIfCancellationRequested();
        HashSet<string> couponCodes = CouponCodePolicy.Normalize(request.CouponCodes);
        DiscountCandidate[] previewCandidates = loaded
            .Where(candidate => CouponCodePolicy.IsAvailable(candidate, couponCodes))
            .ToArray();
        var audience = new DiscountAudience(
            request.CustomerId,
            customerCategoryIds.ToHashSet(),
            storeCategoryIds.ToHashSet(),
            null,
            couponCodes.ToArray());

        var previewWatch = Stopwatch.StartNew();
        var previews = new List<ProductPricePreviewItemResponse>(items.Count);
        foreach (PreviewProductPriceItem item in items)
        {
            cancellationToken.ThrowIfCancellationRequested();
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

        previewWatch.Stop();
        var quoteWatch = Stopwatch.StartNew();
        DiscountQuoteResponse? quote = null;
        if (request.Quote is not null && (request.Quote.Lines?.Count ?? 0) > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            QuoteDiscountsInput quoteInput = request.ResolveAudienceFromServer
                ? request.Quote with
                {
                    CustomerCategoryIds = customerCategoryIds,
                    StoreCategoryIds = storeCategoryIds
                }
                : request.Quote;
            Result<DiscountEvaluation> evaluation = DiscountQuoteEvaluator.Evaluate(now, quoteInput, loaded);
            if (evaluation.IsFailure)
            {
                return Result.Failure<PriceCartResponse>(evaluation.Error);
            }

            quote = DiscountQuoteMapper.ToResponse(evaluation.Value);
        }

        quoteWatch.Stop();
        if (logger.IsEnabled(LogLevel.Information))
        {
            DiscountSchemeLoadTelemetry telemetry = telemetrySnapshot;
            logger.LogInformation(
                "price-cart schemeLoads=1 schemes={Schemes} previewLines={PreviewLines} quoteLines={QuoteLines} connectMs={ConnectMs} loadMs={LoadMs} previewMs={PreviewMs} quoteMs={QuoteMs} candidateMs={CandidateMs} audienceMs={AudienceMs} cacheWaitMs={CacheWaitMs} cacheHit={CacheHit} cacheMiss={CacheMiss} sqlCommands={SqlCommands} requestedProducts={RequestedProducts} distinctProducts={DistinctProducts} candidates={Candidates} audienceMatched={AudienceMatched} loadedDiscounts={LoadedDiscounts} loadedTiers={LoadedTiers} loadedTargets={LoadedTargets} targetMs={TargetMs} tierMs={TierMs} status=success",
                loaded.Count,
                items.Count,
                request.Quote?.Lines?.Count ?? 0,
                connect.ElapsedMilliseconds,
                load.ElapsedMilliseconds,
                previewWatch.ElapsedMilliseconds,
                quoteWatch.ElapsedMilliseconds,
                telemetry?.CandidateQueryMs ?? 0,
                telemetry?.AudienceQueryMs ?? 0,
                telemetry?.AudienceCacheWaitMs ?? 0,
                telemetry?.AudienceCacheHit ?? false,
                telemetry?.AudienceCacheMiss ?? false,
                telemetry?.SqlCommandCount ?? 0,
                telemetry?.RequestedProductCount ?? 0,
                telemetry?.DistinctProductCount ?? 0,
                telemetry?.CandidateDiscountCount ?? 0,
                telemetry?.AudienceMatchedCount ?? 0,
                telemetry?.LoadedDiscountCount ?? 0,
                telemetry?.LoadedTierCount ?? 0,
                telemetry?.LoadedTargetCount ?? 0,
                telemetry?.TargetLoadMs ?? 0,
                telemetry?.TierLoadMs ?? 0);
        }

        return new PriceCartResponse(previews, quote);
    }
}
