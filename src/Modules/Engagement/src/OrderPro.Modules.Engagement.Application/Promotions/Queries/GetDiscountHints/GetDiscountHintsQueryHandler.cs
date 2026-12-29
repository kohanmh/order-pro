using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;
using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Abstractions.Targeting;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotions;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetDiscountHints;

internal sealed class GetDiscountHintsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetDiscountHintsQuery, IReadOnlyList<DiscountHintResponse>>
{
    public async Task<Result<IReadOnlyList<DiscountHintResponse>>> Handle(
        GetDiscountHintsQuery request,
        CancellationToken cancellationToken)
    {
        DateTime now = dateTimeProvider.UtcNow;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        IReadOnlyList<DiscountCandidate> candidates =
            await DiscountSchemeLoader.LoadRunningAsync(
                connection,
                now,
                excludeRequiresCode: true,
                scope: new DiscountSchemeScope([], [], null, [], [], [], PublicAudienceOnly: true),
                cancellationToken: cancellationToken);
        long subtotalMinor = Math.Max(0, request.SubtotalMinorUnits);
        int quantity = Math.Max(0, request.Quantity);
        decimal subtotal = subtotalMinor / 100m;
        DiscountHintResponse[] items = candidates
            .Where(CanonicalTargeting.HasUniversalAudience)
            .Select(x => BuildHint(x, quantity, subtotal))
            .Where(x => x.MissingAmountMinorUnits > 0 || x.MissingQuantity > 0)
            .Take(6)
            .ToArray();
        return items;
    }

    private static DiscountHintResponse BuildHint(DiscountCandidate candidate, int quantity, decimal subtotal)
    {
        DiscountTier[] ladder = [.. candidate.Tiers.OrderBy(tier => tier.TierOrder).ThenBy(tier => tier.Id)];
        long missingAmount = Math.Max(0, (long)Math.Ceiling((candidate.Scheme.MinimumCartAmount - subtotal) * 100m));
        if (candidate.Scheme.Category == DiscountCategory.Volume)
        {
            DiscountTier? next = ladder.FirstOrDefault();
            int missingQuantity = 0;
            if (next is not null && next.CalculationBasis == VolumeCalculationBasis.Unit)
            {
                missingQuantity = (int)Math.Max(0, decimal.Ceiling((next.ThresholdFrom ?? 0m) - quantity));
            }
            else if (next is not null && next.CalculationBasis == VolumeCalculationBasis.Amount)
            {
                missingAmount = Math.Max(
                    missingAmount,
                    (long)Math.Ceiling(Math.Max(0, (next.ThresholdFrom ?? 0m) - subtotal) * 100m));
            }
            else if (next is not null && next.CalculationBasis == VolumeCalculationBasis.None)
            {
                missingQuantity = Math.Max(1, next.MinDistinctProducts ?? 1);
            }
            else if (next is not null)
            {
                missingQuantity = 1;
            }

            return new DiscountHintResponse(
                candidate.Scheme.Id,
                candidate.Scheme.Name,
                DiscoveryText.Describe(candidate.Scheme, ladder),
                missingAmount,
                missingQuantity);
        }

        int missing = Math.Max(0, candidate.Scheme.MinimumQuantity - quantity);
        return new DiscountHintResponse(
            candidate.Scheme.Id,
            candidate.Scheme.Name,
            DiscoveryText.Hint(candidate.Scheme, subtotal, quantity),
            missingAmount,
            missing);
    }
}
