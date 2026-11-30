using OrderPro.Modules.Engagement.Domain.Discounts;
using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.PreviewProductPrices;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAmazingProductCandidates;

internal sealed class GetAmazingProductCandidatesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider,
    ICustomerApi customerApi,
    IPricingApi pricingApi)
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
        IReadOnlyList<AmazingDiscountCandidate> candidates =
            await AmazingProductCandidateLoader.LoadAsync(
                connection,
                now,
                request.CustomerId,
                request.CustomerCategoryIds ?? [],
                request.StoreCategoryIds ?? [],
                couponCodes,
                cancellationToken);

        if (request.StoreId is not Guid storeId)
        {
            return BuildResponse(candidates);
        }

        if (storeId == Guid.Empty || !await customerApi.IsStoreAccessibleAsync(
                Guid.Empty, request.CustomerId, storeId, cancellationToken))
        {
            return new AmazingProductCandidatesResponse([], []);
        }

        IReadOnlyList<Guid> branchIds = await customerApi.GetStoreVendorBranchIdsAsync(
            storeId, cancellationToken);
        if (branchIds.Count == 0)
        {
            return new AmazingProductCandidatesResponse([], []);
        }

        Guid[] candidateIds = [.. candidates.SelectMany(candidate => candidate.ProductQuantities.Keys).Distinct()];
        IReadOnlyList<Guid> eligibleIds = await pricingApi.GetActiveProductIdsForBranchesAsync(
            branchIds, candidateIds, cancellationToken);
        return BuildResponse(candidates, eligibleIds.ToHashSet());
    }

    internal static AmazingProductCandidatesResponse BuildResponse(
        IReadOnlyList<AmazingDiscountCandidate> candidates,
        IReadOnlySet<Guid>? eligibleProductIds = null)
    {
        ScoredCandidate[] scored =
        [
            .. candidates.Select(candidate => new ScoredCandidate(
                candidate,
                Math.Max(
                    candidate.Value,
                    candidate.TierValues.Count == 0 ? 0 : candidate.TierValues.Max())))
        ];

        Guid[] ids = scored
            .SelectMany(item => item.Candidate.ProductQuantities.Keys.Select(productId => new
            {
                ProductId = productId,
                item.PotentialValue,
                item.Candidate.MaximumDiscountAmount,
                item.Candidate.EndsAtUtc
            }))
            .Where(item => eligibleProductIds is null || eligibleProductIds.Contains(item.ProductId))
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
            .Where(candidate => candidate.Category == DiscountCategory.Combo)
            .Where(candidate => eligibleProductIds is null || candidate.ProductQuantities.Keys.All(eligibleProductIds.Contains))
            .Select(candidate => new AmazingComboCandidateResponse(
                candidate.DiscountId,
                candidate.Name,
                candidate.ProductQuantities
                    .Select(product => new AmazingComboProductResponse(product.Key, product.Value))
                    .ToArray()))
            .Where(candidate => candidate.Products.Count > 0)
            .ToArray();
        return new AmazingProductCandidatesResponse(ids, comboCandidates);
    }

    private sealed record ScoredCandidate(AmazingDiscountCandidate Candidate, decimal PotentialValue);
}
