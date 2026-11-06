using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Catalog;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Abstractions.Targeting;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotionDiscovery;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotions;

internal sealed class GetMobilePromotionsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider,
    ICatalogClient catalogClient)
    : IQueryHandler<GetMobilePromotionsQuery, PaginatedResult<MobilePromotionResponse>>
{
    public async Task<Result<PaginatedResult<MobilePromotionResponse>>> Handle(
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
            .Where(CanonicalTargeting.HasUniversalAudience)
            .OrderBy(x => x.Scheme.Name)
            .ThenBy(x => x.Scheme.Id)
            .ToList();

        int totalCount = items.Count;
        int offset = (page - 1) * pageSize;
        List<DiscountCandidate> pageCandidates = offset >= totalCount
            ? []
            : [.. items.Skip(offset).Take(pageSize)];

        Guid[] productIds =
        [
            .. pageCandidates
                .SelectMany(candidate => candidate.ProductIds)
                .Where(productId => productId != Guid.Empty)
                .Distinct()
        ];
        IReadOnlyList<ProductLookupDto> products =
            await catalogClient.GetProductsAsync(productIds, cancellationToken);
        IReadOnlyDictionary<Guid, string> productNames = products
            .Where(product => product.Id != Guid.Empty)
            .GroupBy(product => product.Id)
            .ToDictionary(group => group.Key, group => group.First().Name ?? string.Empty);

        List<MobilePromotionResponse> pageItems =
        [
            .. pageCandidates.Select(candidate => ToMobileResponse(
                PromotionDiscoveryMapper.ToResponse(candidate, soon),
                productNames))
        ];

        return new PaginatedResult<MobilePromotionResponse>(pageItems, page, pageSize, totalCount);
    }

    private static MobilePromotionResponse ToMobileResponse(
        PromotionDiscoveryResponse promotion,
        IReadOnlyDictionary<Guid, string> productNames) =>
        new(
            promotion.Id,
            promotion.Name,
            promotion.Category,
            promotion.Description,
            promotion.EndsAtUtc,
            promotion.EndingSoon,
            promotion.Progress,
            promotion.DiscountType,
            promotion.DiscountValue,
            promotion.DiscountPercent,
            promotion.DiscountAmount,
            promotion.IsExclusive,
            promotion.MinimumPurchaseAmount,
            promotion.MinimumQuantity,
            promotion.MaximumDiscountAmount,
            promotion.MaximumDiscountedQuantity,
            promotion.StartsAtUtc,
            promotion.AutoApply,
            promotion.AutoApplyNote,
            [
                .. promotion.ProductIds.Select(productId =>
                    new MobilePromotionProductResponse(
                        productId,
                        productNames.GetValueOrDefault(productId) ?? string.Empty))
            ],
            promotion.CategoryIds);
}
