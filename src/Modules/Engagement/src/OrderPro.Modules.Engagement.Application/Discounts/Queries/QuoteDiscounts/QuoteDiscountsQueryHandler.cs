using OrderPro.Modules.Engagement.Domain.Discounts;
using Microsoft.Extensions.Logging;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.QuoteDiscounts;

internal sealed class QuoteDiscountsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider,
    ILogger<QuoteDiscountsQueryHandler> logger)
    : IQueryHandler<QuoteDiscountsQuery, DiscountQuoteResponse>
{
    public async Task<Result<DiscountQuoteResponse>> Handle(
        QuoteDiscountsQuery request,
        CancellationToken cancellationToken)
    {
        string? sizeReason = DiscountQuoteSizeGuard.ValidateQuote(request.Quote);
        if (sizeReason is not null)
        {
            logger.LogWarning(
                "Discount quote rejected: Reason={Reason}, LineCount={LineCount}, CouponCount={CouponCount}",
                sizeReason,
                request.Quote.Lines?.Count ?? 0,
                request.Quote.CouponCodes?.Count ?? 0);
            return Result.Failure<DiscountQuoteResponse>(DiscountErrors.InvalidQuoteSize);
        }

        Result<DiscountEvaluation> evaluation = await DiscountQuoteEvaluator.EvaluateAsync(
            dbConnectionFactory,
            dateTimeProvider.UtcNow,
            request.Quote,
            logger,
            cancellationToken);
        if (evaluation.IsFailure)
        {
            return Result.Failure<DiscountQuoteResponse>(evaluation.Error);
        }

        return DiscountQuoteMapper.ToResponse(evaluation.Value);
    }
}

internal sealed class QuoteDiscountAlternativesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider,
    ILogger<QuoteDiscountAlternativesQueryHandler> logger)
    : IQueryHandler<QuoteDiscountAlternativesQuery, IReadOnlyList<DiscountQuoteAlternativeResponse>>
{
    public async Task<Result<IReadOnlyList<DiscountQuoteAlternativeResponse>>> Handle(
        QuoteDiscountAlternativesQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<DiscountQuoteAlternative> alternatives = request.Alternatives ?? [];
        string? sizeReason = DiscountQuoteSizeGuard.ValidateAlternatives(alternatives);
        if (sizeReason is not null)
        {
            logger.LogWarning(
                "Discount quote alternatives rejected: Reason={Reason}, AlternativeCount={AlternativeCount}",
                sizeReason,
                alternatives.Count);
            return Result.Failure<IReadOnlyList<DiscountQuoteAlternativeResponse>>(
                DiscountErrors.InvalidQuoteSize);
        }

        DateTime now = request.EvaluationTimeUtc ?? dateTimeProvider.UtcNow;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        QuoteDiscountLine[] allLines =
        [
            .. alternatives.SelectMany(alternative => alternative.Quote.Lines ?? [])
        ];
        IReadOnlyList<DiscountCandidate> candidates =
            await DiscountSchemeLoader.LoadRunningAsync(
                connection,
                now,
                excludeRequiresCode: false,
                scope: new DiscountSchemeScope(
                    ProductIds: [.. allLines.Select(line => line.ProductId)],
                    CategoryIds: [.. allLines.SelectMany(line => line.CategoryIds ?? [])],
                    CustomerId: alternatives[0].Quote.CustomerId,
                    CustomerCategoryIds: alternatives[0].Quote.CustomerCategoryIds ?? [],
                    StoreCategoryIds: alternatives[0].Quote.StoreCategoryIds ?? [],
                    VendorIds: [.. allLines.Select(line => line.VendorId ?? Guid.Empty)],
                    FilterAudienceCategories: true),
                cancellationToken: cancellationToken);
        if (DiscountQuoteEvaluator.HasUnreliableVolumeSchemes())
        {
            return Result.Failure<IReadOnlyList<DiscountQuoteAlternativeResponse>>(
                DiscountErrors.InvalidVolumeScheme);
        }

        DiscountQuoteEvaluator.LogInvalidPackaging(logger, alternatives[0].Quote, candidates);
        var responses = new List<DiscountQuoteAlternativeResponse>(alternatives.Count);
        foreach (DiscountQuoteAlternative alternative in alternatives)
        {
            Result<DiscountEvaluation> evaluation = DiscountQuoteEvaluator.Evaluate(
                now,
                alternative.Quote,
                candidates);
            if (evaluation.IsFailure)
            {
                string? quoteReason = DiscountQuoteSizeGuard.ValidateQuote(alternative.Quote);
                if (quoteReason is not null)
                {
                    logger.LogWarning(
                        "Discount quote alternative rejected: Reason={Reason}, AlternativeKey={AlternativeKey}, LineCount={LineCount}",
                        quoteReason,
                        alternative.Key,
                        alternative.Quote.Lines?.Count ?? 0);
                }

                return Result.Failure<IReadOnlyList<DiscountQuoteAlternativeResponse>>(evaluation.Error);
            }

            responses.Add(new DiscountQuoteAlternativeResponse(
                alternative.Key,
                DiscountQuoteMapper.ToResponse(evaluation.Value)));
        }

        return responses;
    }
}

internal static class DiscountQuoteEvaluator
{
    public static async Task<Result<DiscountEvaluation>> EvaluateAsync(
        IDbConnectionFactory dbConnectionFactory,
        DateTime now,
        QuoteDiscountsInput quote,
        ILogger? logger = null,
        CancellationToken cancellationToken = default)
    {
        string? sizeReason = DiscountQuoteSizeGuard.ValidateQuote(quote);
        if (sizeReason is not null)
        {
            return Result.Failure<DiscountEvaluation>(DiscountErrors.InvalidQuoteSize);
        }

        IReadOnlyList<QuoteDiscountLine> lines = quote.Lines ?? [];
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        IReadOnlyList<DiscountCandidate> candidates =
            await DiscountSchemeLoader.LoadRunningAsync(
                connection,
                now,
                excludeRequiresCode: false,
                scope: new DiscountSchemeScope(
                    ProductIds: [.. lines.Select(line => line.ProductId)],
                    CategoryIds: [.. lines.SelectMany(line => line.CategoryIds ?? [])],
                    CustomerId: quote.CustomerId,
                    CustomerCategoryIds: quote.CustomerCategoryIds ?? [],
                    StoreCategoryIds: quote.StoreCategoryIds ?? [],
                    VendorIds: [.. lines.Select(line => line.VendorId ?? Guid.Empty)],
                    FilterAudienceCategories: true),
                cancellationToken: cancellationToken);

        if (HasUnreliableVolumeSchemes())
        {
            return Result.Failure<DiscountEvaluation>(DiscountErrors.InvalidVolumeScheme);
        }

        if (logger is not null)
        {
            LogInvalidPackaging(logger, quote, candidates);
        }

        return Evaluate(now, quote, candidates);
    }

    internal static bool HasUnreliableVolumeSchemes() =>
        DiscountSchemeLoadTelemetry.Current?.SkippedInvalidVolumeSchemeCount > 0;

    internal static void LogInvalidPackaging(
        ILogger logger,
        QuoteDiscountsInput quote,
        IReadOnlyList<DiscountCandidate> candidates)
    {
        DiscountLine[] engineLines = (quote.Lines ?? [])
            .Select(x => new DiscountLine(
                x.ItemId,
                x.ProductId,
                x.VendorId,
                x.Quantity,
                x.UnitPriceMinorUnits,
                x.PiecesPerCarton,
                (x.CategoryIds ?? []).ToHashSet(),
                x.VendorBranchId))
            .ToArray();
        VolumeInvalidPackagingLog.Write(logger, candidates, engineLines);
    }

    internal static Result<DiscountEvaluation> Evaluate(
        DateTime now,
        QuoteDiscountsInput quote,
        IReadOnlyList<DiscountCandidate> candidates)
    {
        string? sizeReason = DiscountQuoteSizeGuard.ValidateQuote(quote);
        if (sizeReason is not null)
        {
            return Result.Failure<DiscountEvaluation>(DiscountErrors.InvalidQuoteSize);
        }

        IReadOnlyList<QuoteDiscountLine> lines = quote.Lines ?? [];
        IReadOnlyList<string> coupons = quote.CouponCodes ?? [];
        DiscountLine[] engineLines = lines
            .Select(x => new DiscountLine(
                x.ItemId,
                x.ProductId,
                x.VendorId,
                x.Quantity,
                x.UnitPriceMinorUnits,
                x.PiecesPerCarton,
                (x.CategoryIds ?? []).ToHashSet(),
                x.VendorBranchId))
            .ToArray();
        var audience = new DiscountAudience(
            quote.CustomerId,
            (quote.CustomerCategoryIds ?? []).ToHashSet(),
            (quote.StoreCategoryIds ?? []).ToHashSet(),
            quote.PaymentMethodId,
            coupons);
        return DiscountEngine.Evaluate(engineLines, audience, candidates, now);
    }
}

internal static class DiscountQuoteMapper
{
    public static DiscountQuoteResponse ToResponse(DiscountEvaluation evaluation) =>
        new(
            evaluation.SubtotalMinorUnits,
            evaluation.DiscountMinorUnits,
            evaluation.TotalMinorUnits,
            evaluation.Applied.Select(x => new AppliedDiscountResponse(
                x.DiscountId,
                x.Name,
                x.Code,
                x.AmountMinorUnits,
                x.ReservedQuantity,
                x.Allocations.Select(a => new DiscountLineAllocationResponse(a.ItemId, a.AmountMinorUnits)).ToArray(),
                x.AppliedTierPercent,
                x.AppliedTierFixedAmountMinorUnits))
            .ToArray())
        {
            VolumeRewards =
            [
                .. evaluation.VolumeRewards.Select(reward => new VolumeRewardResponse(
                    reward.DiscountId,
                    reward.VendorId,
                    reward.TierId,
                    reward.Basis,
                    reward.RewardKind,
                    reward.Percent,
                    reward.FixedAmountMinorUnits,
                    reward.GiftOptions.Select(option => new VolumeGiftOptionResponse(
                        option.OptionId,
                        option.Items.Select(item => new VolumeGiftItemResponse(item.ProductId, item.Quantity, item.Unit)).ToArray()))
                        .ToArray(),
                    reward.Name,
                    reward.TierMinimum,
                    reward.TierOrder,
                    reward.MinDistinctProducts,
                    reward.MaxDistinctProducts,
                    reward.ActualDistinctProducts))
            ]
        };
}
