using OrderPro.Modules.Engagement.Domain.Discounts;
using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetDiscountHints;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetDetailedDiscountHints;

internal sealed class GetDetailedDiscountHintsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetDetailedDiscountHintsQuery, IReadOnlyList<DiscountHintResponse>>
{
    public async Task<Result<IReadOnlyList<DiscountHintResponse>>> Handle(
        GetDetailedDiscountHintsQuery request,
        CancellationToken cancellationToken)
    {
        QuoteDiscountsInput input = request.Input;
        IReadOnlyList<QuoteDiscountLine> lines = input.Lines ?? [];
        if (lines.Count > 500)
        {
            return Result.Failure<IReadOnlyList<DiscountHintResponse>>(DiscountErrors.InvalidQuoteSize);
        }

        DateTime now = dateTimeProvider.UtcNow;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        IReadOnlyList<DiscountCandidate> candidates =
            await DiscountSchemeLoader.LoadRunningAsync(
                connection,
                now,
                excludeRequiresCode: true,
                scope: new DiscountSchemeScope(
                    [.. lines.Select(line => line.ProductId)],
                    [.. lines.SelectMany(line => line.CategoryIds ?? [])],
                    input.CustomerId,
                    input.CustomerCategoryIds ?? [],
                    input.StoreCategoryIds ?? [],
                    [.. lines.Select(line => line.VendorId ?? Guid.Empty)],
                    FilterAudienceCategories: true),
                cancellationToken: cancellationToken);
        DiscountLine[] engineLines = lines
            .Select(x => new DiscountLine(
                x.ItemId,
                x.ProductId,
                x.VendorId,
                x.Quantity,
                x.UnitPriceMinorUnits,
                x.PiecesPerCarton,
                (x.CategoryIds ?? []).ToHashSet()))
            .ToArray();
        var audience = new DiscountAudience(
            input.CustomerId,
            (input.CustomerCategoryIds ?? []).ToHashSet(),
            (input.StoreCategoryIds ?? []).ToHashSet(),
            null,
            []);
        Result<IReadOnlyList<DiscountDiscoveryHint>> hints =
            DiscountDiscoveryPolicy.Hints(engineLines, audience, candidates, now);
        if (hints.IsFailure)
        {
            return Result.Failure<IReadOnlyList<DiscountHintResponse>>(hints.Error);
        }

        return hints.Value
            .Select(x => new DiscountHintResponse(
                x.DiscountId,
                x.Name,
                x.Message,
                x.MissingAmountMinorUnits,
                x.MissingQuantity))
            .ToArray();
    }
}
