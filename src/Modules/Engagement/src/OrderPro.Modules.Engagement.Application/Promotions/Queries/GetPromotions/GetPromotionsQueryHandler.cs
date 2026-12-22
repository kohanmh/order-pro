using OrderPro.Modules.Engagement.Domain.Discounts;
using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Abstractions.Targeting;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotions;

internal sealed class GetPromotionsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetPromotionsQuery, IReadOnlyList<PromotionDiscoveryResponse>>
{
    public async Task<Result<IReadOnlyList<PromotionDiscoveryResponse>>> Handle(
        GetPromotionsQuery request,
        CancellationToken cancellationToken)
    {
        DateTime now = dateTimeProvider.UtcNow;
        DateTime soon = now.AddDays(3);
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        IReadOnlyList<DiscountCandidate> candidates =
            await DiscountSchemeLoader.LoadRunningAsync(
                connection,
                now,
                excludeRequiresCode: true,
                scope: new DiscountSchemeScope([], [], null, [], [], [], PublicAudienceOnly: true),
                cancellationToken: cancellationToken);
        PromotionDiscoveryResponse[] items = candidates
            .Where(CanonicalTargeting.HasUniversalAudience)
            .Select(x => PromotionDiscoveryMapper.ToResponse(x, soon))
            .ToArray();
        return items;
    }
}
