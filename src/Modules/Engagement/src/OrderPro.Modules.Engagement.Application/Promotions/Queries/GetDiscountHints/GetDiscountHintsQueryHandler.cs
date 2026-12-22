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
        DiscountTier[] ladder = candidate.Tiers.ToArray();
        long missingAmount = Math.Max(0, (long)Math.Ceiling((candidate.Scheme.MinimumCartAmount - subtotal) * 100m));
        // Carton tiers are judged per product; a cart-wide piece count cannot express
        // the remaining quantity, so only the scheme text is hinted.
        if (candidate.Scheme.Category == DiscountCategory.Volume
            && VolumeQuantityPolicy.IsCarton(candidate.Scheme))
        {
            return new DiscountHintResponse(
                candidate.Scheme.Id,
                candidate.Scheme.Name,
                VolumeQuantityPolicy.Describe(candidate.Scheme, ladder),
                missingAmount,
                0);
        }

        DiscountTier? next = VolumeQuantityPolicy.NextTier(ladder, quantity, subtotal);
        int missingQuantity = next is null
            ? Math.Max(0, candidate.Scheme.MinimumQuantity - quantity)
            : (int)Math.Max(0, (next.MinQuantity ?? 0) - quantity);
        string message = ladder.Length > 0
            ? VolumeQuantityPolicy.NextStepHint(candidate.Scheme, ladder, quantity, subtotal) ?? string.Empty
            : DiscoveryText.Hint(candidate.Scheme, subtotal, quantity);
        return new DiscountHintResponse(
            candidate.Scheme.Id,
            candidate.Scheme.Name,
            message,
            missingAmount,
            missingQuantity);
    }
}
