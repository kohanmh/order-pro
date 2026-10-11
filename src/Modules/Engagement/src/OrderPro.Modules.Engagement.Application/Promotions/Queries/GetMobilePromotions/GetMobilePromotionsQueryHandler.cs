using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Abstractions.Targeting;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotionDiscovery;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotions;

internal sealed class GetMobilePromotionsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetMobilePromotionsQuery, PaginatedResult<PromotionDiscoveryResponse>>
{
    public async Task<Result<PaginatedResult<PromotionDiscoveryResponse>>> Handle(
        GetMobilePromotionsQuery request,
        CancellationToken cancellationToken)
    {
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize switch
        {
            < 1 => 10,
            > 100 => 100,
            _ => request.PageSize
        };

        DateTime now = dateTimeProvider.UtcNow;
        DateTime soon = now.AddDays(3);
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        IReadOnlyList<DiscountCandidate> candidates =
            await DiscountSchemeLoader.LoadRunningAsync(connection, now, excludeRequiresCode: true);

        var items = candidates
            .Where(x => CanonicalTargeting.HasUniversalAudience(x.Scheme.TargetingJson))
            .OrderBy(x => x.Scheme.Name)
            .ThenBy(x => x.Scheme.Id)
            .Select(x => new PromotionDiscoveryResponse(
                x.Scheme.Id,
                x.Scheme.Name,
                x.Scheme.Category.ToString(),
                DiscoveryText.Describe(x.Scheme, x.Tiers),
                x.Scheme.EndsAtUtc,
                x.Scheme.EndsAtUtc.HasValue && x.Scheme.EndsAtUtc <= soon,
                null))
            .ToList();

        int totalCount = items.Count;
        int offset = (page - 1) * pageSize;
        List<PromotionDiscoveryResponse> pageItems = offset >= totalCount
            ? []
            : [.. items.Skip(offset).Take(pageSize)];

        return new PaginatedResult<PromotionDiscoveryResponse>(pageItems, page, pageSize, totalCount);
    }
}
