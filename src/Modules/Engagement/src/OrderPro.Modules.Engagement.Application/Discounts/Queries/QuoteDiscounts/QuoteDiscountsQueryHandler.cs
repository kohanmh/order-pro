using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.QuoteDiscounts;

internal sealed class QuoteDiscountsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<QuoteDiscountsQuery, DiscountQuoteResponse>
{
    public async Task<Result<DiscountQuoteResponse>> Handle(
        QuoteDiscountsQuery request,
        CancellationToken cancellationToken)
    {
        Result<DiscountEvaluation> evaluation = await DiscountQuoteEvaluator.EvaluateAsync(
            dbConnectionFactory,
            dateTimeProvider.UtcNow,
            request.Quote);
        if (evaluation.IsFailure)
        {
            return Result.Failure<DiscountQuoteResponse>(evaluation.Error);
        }

        return DiscountQuoteMapper.ToResponse(evaluation.Value);
    }
}

internal static class DiscountQuoteEvaluator
{
    public static async Task<Result<DiscountEvaluation>> EvaluateAsync(
        IDbConnectionFactory dbConnectionFactory,
        DateTime now,
        QuoteDiscountsInput quote)
    {
        IReadOnlyList<QuoteDiscountLine> lines = quote.Lines ?? [];
        IReadOnlyList<string> coupons = quote.CouponCodes ?? [];
        if (lines.Count is 0 or > 500 || coupons.Count > 20)
        {
            return Result.Failure<DiscountEvaluation>(DiscountErrors.InvalidQuoteSize);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        IReadOnlyList<DiscountCandidate> candidates =
            await DiscountSchemeLoader.LoadRunningAsync(connection, now, excludeRequiresCode: false);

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
                x.Allocations.Select(a => new DiscountLineAllocationResponse(a.ItemId, a.AmountMinorUnits)).ToArray()))
            .ToArray());
}
