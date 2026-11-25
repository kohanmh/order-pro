using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.PreviewProductPrices;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAmazingProductCandidates;

internal sealed class GetAmazingProductCandidatesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetAmazingProductCandidatesQuery, AmazingProductCandidatesResponse>
{
    public async Task<Result<AmazingProductCandidatesResponse>> Handle(
        GetAmazingProductCandidatesQuery request,
        CancellationToken cancellationToken)
    {
        if (request.CustomerId == Guid.Empty)
        {
            return Result.Failure<AmazingProductCandidatesResponse>(DiscountErrors.InvalidPreview);
        }

        DateTime now = dateTimeProvider.UtcNow;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        HashSet<string> couponCodes = CouponCodePolicy.Normalize(request.CouponCodes);
        IReadOnlyList<DiscountCandidate> candidates =
            await DiscountSchemeLoader.LoadRunningAsync(
                connection,
                now,
                excludeRequiresCode: couponCodes.Count == 0);
        var audience = new DiscountAudience(
            request.CustomerId,
            (request.CustomerCategoryIds ?? []).ToHashSet(),
            (request.StoreCategoryIds ?? []).ToHashSet(),
            null,
            couponCodes.ToArray());
        Guid[] ids = candidates
            .Where(candidate => CouponCodePolicy.IsAvailable(candidate, couponCodes))
            .Where(x => x.Scheme.Category is DiscountCategory.Product
                or DiscountCategory.Volume
                or DiscountCategory.Combo)
            .Where(x => DiscountEngine.AudienceMatches(x, audience))
            .SelectMany(candidate => candidate.ProductIds.Select(productId => new
            {
                ProductId = productId,
                PotentialValue = Math.Max(
                    candidate.Scheme.Value,
                    candidate.Tiers.Count == 0 ? 0 : candidate.Tiers.Max(tier => tier.Value)),
                candidate.Scheme.MaximumDiscountAmount,
                candidate.Scheme.EndsAtUtc
            }))
            .GroupBy(item => item.ProductId)
            .Select(group => new
            {
                ProductId = group.Key,
                PotentialValue = group.Max(item => item.PotentialValue),
                MaximumDiscountAmount = group.Max(item => item.MaximumDiscountAmount),
                EndsAtUtc = group.Min(item => item.EndsAtUtc)
            })
            .OrderByDescending(item => item.PotentialValue)
            .ThenByDescending(item => item.MaximumDiscountAmount)
            .ThenBy(item => item.EndsAtUtc ?? DateTime.MaxValue)
            .ThenBy(item => item.ProductId)
            .Take(100)
            .Select(item => item.ProductId)
            .ToArray();
        AmazingComboCandidateResponse[] comboCandidates = candidates
            .Where(candidate => CouponCodePolicy.IsAvailable(candidate, couponCodes))
            .Where(candidate => candidate.Scheme.Category == DiscountCategory.Combo)
            .Where(candidate => DiscountEngine.AudienceMatches(candidate, audience))
            .Select(candidate => new AmazingComboCandidateResponse(
                candidate.Scheme.Id,
                candidate.Scheme.Name,
                candidate.ProductIds
                    .Select(productId => new AmazingComboProductResponse(
                        productId,
                        Math.Max(0, candidate.ProductQuantities?.GetValueOrDefault(productId) ?? 0)))
                    .ToArray()))
            .Where(candidate => candidate.Products.Count > 0)
            .ToArray();
        return new AmazingProductCandidatesResponse(ids, comboCandidates);
    }
}
