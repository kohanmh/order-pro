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
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        IReadOnlyList<DiscountCandidate> candidates =
            await DiscountSchemeLoader.LoadRunningAsync(connection, now, excludeRequiresCode: true, cancellationToken: cancellationToken);
        long subtotalMinor = Math.Max(0, request.SubtotalMinorUnits);
        int quantity = Math.Max(0, request.Quantity);
        decimal subtotal = subtotalMinor / 100m;
        DiscountHintResponse[] items = candidates
            .Where(CanonicalTargeting.HasUniversalAudience)
            .Select(x =>
            {
                DiscountTier[] ladder = x.Tiers.ToArray();
                DiscountTier? next = VolumeQuantityPolicy.NextTier(ladder, quantity, subtotal);
                int missingQuantity = next is null
                    ? Math.Max(0, x.Scheme.MinimumQuantity - quantity)
                    : Math.Max(0, next.MinQuantity - quantity);
                string message = ladder.Length > 0
                    ? VolumeQuantityPolicy.NextStepHint(x.Scheme, ladder, quantity, subtotal) ?? string.Empty
                    : DiscoveryText.Hint(x.Scheme, subtotal, quantity);
                return new DiscountHintResponse(
                    x.Scheme.Id,
                    x.Scheme.Name,
                    message,
                    Math.Max(0, (long)Math.Ceiling((x.Scheme.MinimumCartAmount - subtotal) * 100m)),
                    missingQuantity);
            })
            .Where(x => x.MissingAmountMinorUnits > 0 || x.MissingQuantity > 0)
            .Take(6)
            .ToArray();
        return items;
    }
}
