using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts;
using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.PreviewProductPrices;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.Shared;
using OrderPro.Modules.Pricing.PublicApi;
using Microsoft.Extensions.Logging;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAmazingProductCandidates;

internal sealed class GetAmazingProductCandidatesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider,
    IPricingApi pricingApi,
    ICatalogApi catalogApi,
    ICustomerApi customerApi,
    IDiscountEvaluationContextResolver scopeResolver,
    ILogger<GetAmazingProductCandidatesQueryHandler> logger)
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
        if (request.VendorBranchId == Guid.Empty || request.VendorBranchId.HasValue && !request.StoreId.HasValue)
        {
            return Result.Failure<AmazingProductCandidatesResponse>(DiscountErrors.InvalidPreview);
        }

        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, string.Empty);

        Guid? vendorId = null;
        Guid storeId = Guid.Empty;
        IReadOnlyList<Guid> branchIds;
        IReadOnlyList<Guid> customerCategoryIds;
        IReadOnlyList<Guid> storeCategoryIds;
        IReadOnlyList<Guid>? catalogVendorIds = request.VendorIds;
        DateTime now = dateTimeProvider.UtcNow;
        if (request.StoreId is Guid requestedStore)
        {
            storeId = requestedStore;
            Result<DiscountEvaluationContext> scopeResult = await scopeResolver.ResolveStorefrontAsync(
                request.UserId,
                request.CustomerId,
                storeId,
                DiscountEvaluationPurpose.AmazingCandidates,
                now,
                cancellationToken: cancellationToken);
            if (scopeResult.IsFailure)
            {
                return Result.Failure<AmazingProductCandidatesResponse>(scopeResult.Error);
            }

            DiscountEvaluationContext scope = scopeResult.Value;
            if (scope.State == DiscountScopeState.Empty)
            {
                return new AmazingProductCandidatesResponse([], [], [], page, pageSize, 0, false);
            }

            customerCategoryIds = [.. scope.CustomerCategoryIds];
            storeCategoryIds = [.. scope.StoreCategoryIds];
            branchIds = [.. scope.VendorBranchIds];
            HashSet<Guid> allowedVendors = [.. scope.VendorIds.Where(id => id != Guid.Empty)];
            if (request.VendorIds is { Count: > 0 })
            {
                catalogVendorIds = [.. request.VendorIds.Where(allowedVendors.Contains).Distinct()];
                if (catalogVendorIds.Count == 0)
                {
                    return new AmazingProductCandidatesResponse([], [], [], page, pageSize, 0, false);
                }
            }

            if (request.VendorBranchId is Guid requestedBranch)
            {
                if (!branchIds.Contains(requestedBranch))
                {
                    return Result.Failure<AmazingProductCandidatesResponse>(DiscountErrors.StoreNotAllowed);
                }

                IReadOnlyList<PricingVendorBranchLookup> branches =
                    await pricingApi.LookupVendorBranchesAsync([requestedBranch], cancellationToken);
                PricingVendorBranchLookup? resolvedBranch = branches.FirstOrDefault(item => item.Id == requestedBranch);
                if (resolvedBranch is null || resolvedBranch.VendorId == Guid.Empty)
                {
                    return Result.Failure<AmazingProductCandidatesResponse>(DiscountErrors.StoreNotAllowed);
                }

                vendorId = resolvedBranch.VendorId;
            }
        }
        else
        {
            Result<DiscountEvaluationContext> customerScope = await scopeResolver.ResolveCustomerAsync(
                request.CustomerId,
                DiscountEvaluationPurpose.AmazingCandidates,
                now,
                request.CouponCodes,
                cancellationToken);
            if (customerScope.IsFailure)
            {
                return Result.Failure<AmazingProductCandidatesResponse>(customerScope.Error);
            }

            customerCategoryIds = [.. customerScope.Value.CustomerCategoryIds];
            storeCategoryIds = [];
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        HashSet<string> couponCodes = CouponCodePolicy.Normalize(request.CouponCodes);
        IReadOnlyList<AmazingDiscountCandidate> candidates =
            await AmazingProductCandidateLoader.LoadAsync(
                connection,
                now,
                request.CustomerId,
                customerCategoryIds,
                storeCategoryIds,
                couponCodes,
                vendorId,
                cancellationToken);

        if (request.StoreId is null)
        {
            return BuildResponse(candidates, page: page, pageSize: pageSize);
        }

        Guid[] candidateIds = [.. candidates.SelectMany(candidate => candidate.ProductQuantities.Keys).Distinct()];
        if (candidateIds.Length == 0)
        {
            return BuildResponse(candidates, page: page, pageSize: pageSize);
        }

        Result<IReadOnlyList<PricingSupplyOffer>> eligibleOffers = await StoreSupplyOfferScope.ResolveActiveAsync(
            customerApi,
            catalogApi,
            pricingApi,
            storeId,
            candidateIds,
            vendorIds: null,
            request.VendorBranchId,
            cancellationToken);
        if (eligibleOffers.IsFailure)
        {
            return Result.Failure<AmazingProductCandidatesResponse>(eligibleOffers.Error);
        }

        var eligibleSet = eligibleOffers.Value.Select(offer => offer.ProductId).ToHashSet();
        Guid[] rankedIds = RankProductIds(candidates, eligibleSet);

        (string? sortBy, string? sortDirection) = MapCatalogSort(request.Sort);
        Result<IReadOnlyList<Guid>> orderedResult = await catalogApi.FilterStorefrontCandidateIdsResultAsync(
            new CatalogStorefrontCandidateFilterRequest(
                rankedIds,
                storeId,
                request.BrandIds,
                catalogVendorIds,
                request.CategoryIds,
                sortBy,
                sortDirection),
            cancellationToken);
        if (orderedResult.IsFailure)
        {
            return Result.Failure<AmazingProductCandidatesResponse>(orderedResult.Error);
        }

        IReadOnlyList<Guid> orderedIds = orderedResult.Value;

        HashSet<Guid>? comboEligible = null;
        if (request.VendorBranchId is Guid)
        {
            Guid[] comboProductIds =
            [
                .. candidates.Where(candidate => candidate.Category == DiscountCategory.Combo)
                    .SelectMany(candidate => candidate.ProductQuantities.Keys)
                    .Distinct()
            ];
            if (comboProductIds.Length == 0)
            {
                comboEligible = [];
            }
            else
            {
                Result<IReadOnlyList<PricingSupplyOffer>> comboOffers = await StoreSupplyOfferScope.ResolveActiveAsync(
                    customerApi,
                    catalogApi,
                    pricingApi,
                    storeId,
                    comboProductIds,
                    vendorIds: null,
                    narrowedBranchId: null,
                    cancellationToken);
                if (comboOffers.IsFailure)
                {
                    return Result.Failure<AmazingProductCandidatesResponse>(comboOffers.Error);
                }

                comboEligible = comboOffers.Value.Select(offer => offer.ProductId).ToHashSet();
            }
        }

        AmazingProductCandidatesResponse response = BuildResponse(
            candidates,
            orderedIds.ToHashSet(),
            page,
            pageSize,
            comboEligible,
            orderedIds);
        if (logger.IsEnabled(LogLevel.Information))
        {
            var telemetry = DiscountSchemeLoadTelemetry.Snapshot();
            logger.LogInformation(
                "Branch discount candidates: StoreId={StoreId}, BranchId={BranchId}, VendorId={VendorId}, BeforeBranch={BeforeBranch}, ActiveBranchOffers={ActiveBranchOffers}, AfterFilter={AfterFilter}, AfterPaging={AfterPaging}, ComboCandidates={ComboCandidates}, CandidateDiscountCount={CandidateDiscountCount}, AudienceMatchedCount={AudienceMatchedCount}, AudienceSqlCommands={AudienceSqlCommands}, AudienceCacheHit={AudienceCacheHit}, AudienceCacheMiss={AudienceCacheMiss}, AudienceQueryMs={AudienceQueryMs}",
                storeId, request.VendorBranchId, vendorId, candidateIds.Length, eligibleSet.Count,
                orderedIds.Count, response.ProductIds.Count, response.ComboCandidates.Count,
                telemetry.CandidateDiscountCount, telemetry.AudienceMatchedCount, telemetry.SqlCommandCount,
                telemetry.AudienceCacheHit, telemetry.AudienceCacheMiss, telemetry.AudienceQueryMs);
        }
        return response;
    }

    internal static Guid[] RankProductIds(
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

        return
        [
            .. scored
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
                .Select(item => item.ProductId)
        ];
    }

    internal static AmazingProductCandidatesResponse BuildResponse(
        IReadOnlyList<AmazingDiscountCandidate> candidates,
        IReadOnlySet<Guid>? eligibleProductIds = null,
        int page = 1,
        int pageSize = 100,
        IReadOnlySet<Guid>? comboEligibleProductIds = null,
        IReadOnlyList<Guid>? orderedProductIds = null)
    {
        // Ranking and store/catalog filtering happen before paging so a page
        // never surfaces ineligible products ahead of eligible ones.
        Guid[] rankedIds = orderedProductIds is not null
            ? [.. orderedProductIds]
            : RankProductIds(candidates, eligibleProductIds);
        int totalCount = rankedIds.Length;
        int normalizedPage = page < 1 ? 1 : page;
        int normalizedPageSize = pageSize < 1 ? 10 : Math.Min(pageSize, 100);
        Guid[] ids =
        [
            .. rankedIds
                .Skip((normalizedPage - 1) * normalizedPageSize)
                .Take(normalizedPageSize)
        ];
        AmazingComboCandidateResponse[] comboCandidates = candidates
            .Where(candidate => candidate.Category == DiscountCategory.Combo)
            .Where(candidate => eligibleProductIds is null
                || candidate.ProductQuantities.Keys.Any(eligibleProductIds.Contains))
            .Where(candidate => CanOfferCombo(candidate, comboEligibleProductIds ?? eligibleProductIds))
            .Select(ToComboResponse)
            .Where(candidate => candidate.Products.Count > 0)
            .ToArray();
        AmazingCartonVolumeCandidateResponse[] cartonVolumeCandidates =
            MapVolumeCandidates(candidates, DiscountQuantityUnit.Carton, eligibleProductIds);
        AmazingCartonVolumeCandidateResponse[] pieceVolumeCandidates =
            MapVolumeCandidates(candidates, DiscountQuantityUnit.Piece, eligibleProductIds);
        AmazingCartonVolumeCandidateResponse[] rialVolumeCandidates =
            MapVolumeCandidates(candidates, DiscountQuantityUnit.Rial, eligibleProductIds);
        // Combo candidates are not paged: they describe multi-product targets
        // whose products may span pages of the ranked product list.
        return new AmazingProductCandidatesResponse(
            ids,
            comboCandidates,
            cartonVolumeCandidates,
            normalizedPage,
            normalizedPageSize,
            totalCount,
            normalizedPage * normalizedPageSize < totalCount,
            pieceVolumeCandidates,
            rialVolumeCandidates);
    }

    /// <summary>
    /// Maps customer catalog sort tokens to Catalog PublicApi sortBy/direction.
    /// Empty / default keeps discount ranking (Catalog preserves input order).
    /// </summary>
    internal static (string? SortBy, string? SortDirection) MapCatalogSort(string? sort)
    {
        if (string.IsNullOrWhiteSpace(sort))
        {
            return (null, null);
        }

        if (string.Equals(sort, "priceAsc", StringComparison.OrdinalIgnoreCase)
            || string.Equals(sort, "price_asc", StringComparison.OrdinalIgnoreCase))
        {
            return ("price", "asc");
        }

        if (string.Equals(sort, "priceDesc", StringComparison.OrdinalIgnoreCase)
            || string.Equals(sort, "price_desc", StringComparison.OrdinalIgnoreCase))
        {
            return ("price", "desc");
        }

        if (string.Equals(sort, "price", StringComparison.OrdinalIgnoreCase))
        {
            return ("price", "asc");
        }

        return (null, null);
    }

    private static AmazingCartonVolumeCandidateResponse[] MapVolumeCandidates(
        IReadOnlyList<AmazingDiscountCandidate> candidates,
        DiscountQuantityUnit unit,
        IReadOnlySet<Guid>? eligibleProductIds) =>
        candidates
            .Where(candidate => candidate.Category == DiscountCategory.Volume
                && candidate.Tiers.Any(tier =>
                    MatchesAmazingUnit(tier, unit)
                    && tier.ProductIds is { Count: > 0 }))
            .Select(candidate =>
            {
                Guid[] productIds =
                [
                    .. candidate.Tiers
                        .SelectMany(tier => tier.ProductIds ?? [])
                        .Distinct()
                        .Where(productId =>
                            eligibleProductIds is null || eligibleProductIds.Contains(productId))
                ];
                if (productIds.Length == 0)
                {
                    return null;
                }

                AmazingCartonVolumeTierResponse[] tiers =
                [
                    .. candidate.Tiers.Select(tier => new AmazingCartonVolumeTierResponse(
                        tier.MinQuantity,
                        tier.MaxQuantity,
                        tier.MinAmount,
                        tier.Value,
                        tier.ProductIds,
                        tier.CalculationBasis,
                        tier.TierOrder,
                        string.IsNullOrWhiteSpace(tier.RewardKind) ? null : tier.RewardKind,
                        tier.TierId,
                        tier.MinDistinctProducts,
                        tier.MaxDistinctProducts,
                        tier.MinCartons,
                        tier.MaxCartons,
                        tier.MaxAmount,
                        tier.RewardScope,
                        tier.Products is null
                            ? null
                            : [.. tier.Products.Select(product => new AmazingCartonVolumeTierProductResponse(
                                product.ProductId,
                                product.MinQuantity,
                                product.MaxQuantity,
                                product.IsRequired))]))
                ];
                bool isPercentReward = tiers.Length > 0
                    && tiers.All(tier =>
                        string.IsNullOrWhiteSpace(tier.RewardKind)
                            ? candidate.ValueKind == PromotionValueKind.Percent
                            : string.Equals(tier.RewardKind, "Percent", StringComparison.OrdinalIgnoreCase));
                return new AmazingCartonVolumeCandidateResponse(
                    candidate.DiscountId,
                    candidate.Name,
                    productIds,
                    tiers,
                    isPercentReward);
            })
            .OfType<AmazingCartonVolumeCandidateResponse>()
            .ToArray();

    private static bool MatchesAmazingUnit(AmazingDiscountTierCandidate tier, DiscountQuantityUnit unit) =>
        unit switch
        {
            DiscountQuantityUnit.Carton =>
                tier.MinCartons is not null
                || tier.MaxCartons is not null
                || string.Equals(tier.CalculationBasis, "Carton", StringComparison.OrdinalIgnoreCase),
            DiscountQuantityUnit.Rial =>
                tier.MinAmount > 0
                || tier.MaxAmount is > 0
                || string.Equals(tier.CalculationBasis, "Amount", StringComparison.OrdinalIgnoreCase)
                || string.Equals(tier.CalculationBasis, "Rial", StringComparison.OrdinalIgnoreCase),
            _ =>
                !string.Equals(tier.CalculationBasis, "Carton", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(tier.CalculationBasis, "Amount", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(tier.CalculationBasis, "Rial", StringComparison.OrdinalIgnoreCase)
                && (
                    tier.MinQuantity is not null
                    || tier.MaxQuantity is not null
                    || tier.MinDistinctProducts is not null
                    || tier.MaxDistinctProducts is not null
                    || (tier.Products ?? []).Any(product =>
                        product.IsRequired || product.MinQuantity is not null || product.MaxQuantity is not null)
                    || string.Equals(tier.CalculationBasis, "Unit", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(tier.CalculationBasis, "Piece", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(tier.CalculationBasis, "None", StringComparison.OrdinalIgnoreCase)
                    || (string.IsNullOrWhiteSpace(tier.CalculationBasis)
                        && (tier.MinQuantity is not null || tier.MaxQuantity is not null
                            || (tier.MinCartons is null && tier.MaxCartons is null && tier.MinAmount <= 0))))
        };

    private static bool CanOfferCombo(AmazingDiscountCandidate candidate, IReadOnlySet<Guid>? offered) =>
        offered is null || (candidate.ComboRules?.CanBeOffered(offered)
            ?? candidate.ProductQuantities.Keys.All(offered.Contains));

    private static AmazingComboCandidateResponse ToComboResponse(AmazingDiscountCandidate candidate)
    {
        ComboDiscountRules? rules = candidate.ComboRules;
        if (rules is null)
        {
            return new AmazingComboCandidateResponse(candidate.DiscountId, candidate.Name,
                [.. candidate.ProductQuantities.Select(item => new AmazingComboProductResponse(item.Key, item.Value))]);
        }

        return new AmazingComboCandidateResponse(candidate.DiscountId, candidate.Name,
            [.. rules.Products.Select(item => new AmazingComboProductResponse(
                item.ProductId, item.Quantity ?? 1, item.IsRequired, item.Comparison == ComboQuantityComparison.Exact))],
            rules.MinimumDistinctProducts, rules.MaximumDistinctProducts);
    }

    private sealed record ScoredCandidate(AmazingDiscountCandidate Candidate, decimal PotentialValue);
}
