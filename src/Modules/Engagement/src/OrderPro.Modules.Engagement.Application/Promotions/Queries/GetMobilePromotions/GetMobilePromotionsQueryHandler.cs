using OrderPro.Modules.Engagement.Domain.Discounts;
using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.Application.Abstractions.Catalog;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Discounts;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotions;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.Shared;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotions;

internal sealed class GetMobilePromotionsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider,
    IStorageProvider storage,
    ICatalogClient catalogClient,
    ICatalogApi catalogApi,
    ICustomerApi customerApi,
    IPricingApi pricingApi,
    IDiscountEvaluationContextResolver scopeResolver)
    : IQueryHandler<GetMobilePromotionsQuery, PaginatedResult<MobilePromotionResponse>>
{
    public async Task<Result<PaginatedResult<MobilePromotionResponse>>> Handle(
        GetMobilePromotionsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.CustomerId == Guid.Empty || request.StoreId == Guid.Empty)
        {
            return Result.Failure<PaginatedResult<MobilePromotionResponse>>(DiscountErrors.StoreScopeRequired);
        }

        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);

        DateTime now = dateTimeProvider.UtcNow;
        Result<DiscountEvaluationContext> scopeResult = await scopeResolver.ResolveStorefrontAsync(
            request.UserId,
            request.CustomerId,
            request.StoreId,
            DiscountEvaluationPurpose.PromotionDiscovery,
            now,
            cancellationToken: cancellationToken);
        if (scopeResult.IsFailure)
        {
            return Result.Failure<PaginatedResult<MobilePromotionResponse>>(scopeResult.Error);
        }

        DiscountEvaluationContext scope = scopeResult.Value;
        if (scope.State == DiscountScopeState.Empty)
        {
            return new PaginatedResult<MobilePromotionResponse>([], page, pageSize, 0);
        }

        var discountAudience = new DiscountAudience(
            scope.CustomerId,
            scope.CustomerCategoryIds.ToHashSet(),
            scope.StoreCategoryIds.ToHashSet(),
            PaymentMethodId: null,
            CouponCodes: []);

        DateTime soon = now.AddDays(3);
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        // Requires-code schemes stay excluded: there is no discoverability flag on Discount.
        // Public list must not invent a "show every coded scheme" exception.
        IReadOnlyList<DiscountCandidate> candidates =
            await DiscountSchemeLoader.LoadRunningAsync(
                connection,
                now,
                excludeRequiresCode: true,
                scope: scope.ToSchemeScope([], [], filterAudienceCategories: true),
                cancellationToken: cancellationToken);

        List<DiscountCandidate> audienceMatched =
        [
            .. candidates.Where(candidate =>
                DiscountAudiencePolicy.Matches(candidate, discountAudience)
                && candidate.Scheme.HasReservableCapacity(0))
        ];

        Result<HashSet<Guid>> offeredResult = await LoadOfferedProductIdsAsync(
            request.StoreId,
            audienceMatched,
            cancellationToken);
        if (offeredResult.IsFailure)
        {
            return Result.Failure<PaginatedResult<MobilePromotionResponse>>(offeredResult.Error);
        }

        HashSet<Guid> offeredProductIds = offeredResult.Value;

        HashSet<Guid> assignedVendors = LoadAssignedVendors(scope.VendorIds, audienceMatched);

        List<DiscountCandidate> eligible =
        [
            .. audienceMatched
                .Where(candidate => IsOfferEligible(candidate, offeredProductIds, assignedVendors))
                .OrderBy(candidate => candidate.Scheme.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(candidate => candidate.Scheme.Id)
        ];

        if (term.Length > 0)
        {
            Guid[] searchProductIds =
            [
                .. eligible
                    .SelectMany(candidate => candidate.ProductIds)
                    .Where(productId => productId != Guid.Empty && offeredProductIds.Contains(productId))
                    .Distinct()
            ];
            IReadOnlyList<ProductLookupDto> searchProducts =
                await catalogClient.GetProductsAsync(searchProductIds, cancellationToken);
            var searchProductNames = searchProducts
                .Where(product => product.Id != Guid.Empty)
                .GroupBy(product => product.Id)
                .ToDictionary(group => group.Key, group => group.First().Name ?? string.Empty);

            eligible =
            [
                .. eligible.Where(candidate =>
                    candidate.Scheme.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || candidate.Scheme.Id.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                    || PromotionDiscoveryMapper.ToResponse(candidate, soon).Category.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || PromotionDiscoveryMapper.ToResponse(candidate, soon).Description.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || candidate.ProductIds.Any(productId =>
                        searchProductNames.TryGetValue(productId, out string? name)
                        && name.Contains(term, StringComparison.OrdinalIgnoreCase)))
            ];
        }

        int totalCount = eligible.Count;
        int offset = (page - 1) * pageSize;
        List<DiscountCandidate> pageCandidates = offset >= totalCount
            ? []
            : [.. eligible.Skip(offset).Take(pageSize)];

        Guid[] productIds =
        [
            .. pageCandidates
                .SelectMany(candidate => candidate.ProductIds)
                .Where(productId => productId != Guid.Empty && offeredProductIds.Contains(productId))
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
                candidate,
                PromotionDiscoveryMapper.ToResponse(candidate, soon),
                productNames,
                offeredProductIds,
                DiscountImagePlanner.ToPublicOrNull(storage, candidate.Scheme.ImagePath)))
        ];

        return new PaginatedResult<MobilePromotionResponse>(pageItems, page, pageSize, totalCount);
    }

    internal static Result<CustomerStorefrontAudience> ResolveAudience(
        CustomerStorefrontAudienceLookup lookup) =>
        lookup.Status switch
        {
            CustomerStorefrontAudienceStatus.Accessible when lookup.Audience is not null =>
                lookup.Audience,
            CustomerStorefrontAudienceStatus.CustomerNotFound =>
                Result.Failure<CustomerStorefrontAudience>(DiscountErrors.CustomerNotFound),
            CustomerStorefrontAudienceStatus.StoreNotAllowed =>
                Result.Failure<CustomerStorefrontAudience>(DiscountErrors.StoreNotAllowed),
            _ => Result.Failure<CustomerStorefrontAudience>(DiscountErrors.AudienceUnavailable)
        };

    internal static bool IsOfferEligible(
        DiscountCandidate candidate,
        IReadOnlySet<Guid> offeredProductIds,
        IReadOnlySet<Guid> assignedVendors)
    {
        if (candidate.Scheme.ComboRules is ComboDiscountRules rules)
        {
            return rules.CanBeOffered(offeredProductIds);
        }

        if (candidate.ProductIds.Count > 0)
        {
            return candidate.ProductIds.Any(offeredProductIds.Contains);
        }

        if (candidate.VendorIds.Count > 0)
        {
            return candidate.VendorIds.Any(assignedVendors.Contains);
        }

        // Category-only or fully open schemes: no explicit product dump required.
        return true;
    }

    private async Task<Result<HashSet<Guid>>> LoadOfferedProductIdsAsync(
        Guid storeId,
        IReadOnlyList<DiscountCandidate> candidates,
        CancellationToken cancellationToken)
    {
        Guid[] productIds =
        [
            .. candidates
                .SelectMany(candidate => candidate.ProductIds)
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];
        if (productIds.Length == 0)
        {
            return new HashSet<Guid>();
        }

        Result<IReadOnlyList<PricingSupplyOffer>> offers = await StoreSupplyOfferScope.ResolveActiveAsync(
            customerApi,
            catalogApi,
            pricingApi,
            storeId,
            productIds,
            vendorIds: null,
            narrowedBranchId: null,
            cancellationToken);
        if (offers.IsFailure)
        {
            return Result.Failure<HashSet<Guid>>(offers.Error);
        }

        return offers.Value.Select(offer => offer.ProductId).ToHashSet();
    }

    private static HashSet<Guid> LoadAssignedVendors(
        IReadOnlyCollection<Guid> vendorIds,
        IReadOnlyList<DiscountCandidate> candidates)
    {
        bool needsVendors = candidates.Any(candidate =>
            candidate.ProductIds.Count == 0 && candidate.VendorIds.Count > 0);
        if (!needsVendors)
        {
            return [];
        }

        return vendorIds.Where(id => id != Guid.Empty).ToHashSet();
    }

    internal static MobilePromotionResponse ToMobileResponse(
        DiscountCandidate candidate,
        PromotionDiscoveryResponse promotion,
        IReadOnlyDictionary<Guid, string> productNames,
        IReadOnlySet<Guid> offeredProductIds,
        string? imagePath = null)
    {
        // Multi-tier ladders must not surface one step as the whole-scheme value.
        bool multiTier = candidate.Tiers.Count > 1;
        decimal discountValue = multiTier ? 0m : promotion.DiscountValue;
        decimal discountPercent = multiTier ? 0m : promotion.DiscountPercent;
        decimal discountAmount = multiTier ? 0m : promotion.DiscountAmount;

        return new(
            promotion.Id,
            promotion.Name,
            promotion.Category,
            promotion.Description,
            promotion.EndsAtUtc,
            promotion.EndingSoon,
            promotion.Progress,
            promotion.DiscountType,
            discountValue,
            discountPercent,
            discountAmount,
            promotion.IsExclusive,
            promotion.MinimumPurchaseAmount,
            promotion.MinimumQuantity,
            promotion.MaximumDiscountAmount,
            promotion.MaximumDiscountedQuantity,
            promotion.StartsAtUtc,
            promotion.AutoApply,
            promotion.AutoApplyNote,
            [
                .. promotion.ProductIds
                    .Where(offeredProductIds.Contains)
                    .Select(productId =>
                        new MobilePromotionProductResponse(
                            productId,
                            productNames.GetValueOrDefault(productId) ?? string.Empty))
            ],
            promotion.CategoryIds,
            imagePath);
    }
}
