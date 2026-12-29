using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotions;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotions;
using OrderPro.Modules.Engagement.Application.Abstractions.Catalog;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionProducts;

internal sealed class GetMobilePromotionProductsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider,
    ICatalogApi catalogApi,
    ICatalogClient catalogClient,
    ICustomerApi customerApi,
    IPricingApi pricingApi)
    : IQueryHandler<GetMobilePromotionProductsQuery, MobilePromotionProductsResponse>
{
    public async Task<Result<MobilePromotionProductsResponse>> Handle(
        GetMobilePromotionProductsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.CustomerId == Guid.Empty || request.StoreId == Guid.Empty || request.PromotionId == Guid.Empty)
        {
            return Result.Failure<MobilePromotionProductsResponse>(DiscountErrors.StoreScopeRequired);
        }

        CustomerStorefrontAudienceLookup lookup = await customerApi.GetStorefrontAudienceAsync(
            request.UserId, request.CustomerId, request.StoreId, cancellationToken);
        Result<CustomerStorefrontAudience> audience = GetMobilePromotionsQueryHandler.ResolveAudience(lookup);
        if (audience.IsFailure)
        {
            return Result.Failure<MobilePromotionProductsResponse>(audience.Error);
        }

        DateTime now = dateTimeProvider.UtcNow;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        DiscountCandidate? candidate = await DiscountSchemeLoader.LoadByIdAsync(
            connection, request.PromotionId, audience.Value.CustomerId, cancellationToken);
        if (candidate is null || !candidate.Scheme.IsRunning(now))
        {
            return Result.Failure<MobilePromotionProductsResponse>(DiscountErrors.NotFound(request.PromotionId));
        }

        var discountAudience = new DiscountAudience(
            audience.Value.CustomerId,
            audience.Value.CustomerCategoryIds.ToHashSet(),
            audience.Value.StoreCategoryIds.ToHashSet(),
            null,
            []);
        if (!DiscountAudiencePolicy.Matches(candidate, discountAudience)
            || !candidate.Scheme.HasReservableCapacity(0))
        {
            return Result.Failure<MobilePromotionProductsResponse>(DiscountErrors.StoreNotAllowed);
        }

        Result<IReadOnlyList<Guid>> explicitScope = await LoadExplicitScopeAsync(request, candidate, cancellationToken);
        if (explicitScope.IsFailure)
        {
            return Result.Failure<MobilePromotionProductsResponse>(explicitScope.Error);
        }

        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = Math.Clamp(request.PageSize, 1, 100);
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        Guid[] ids;
        if (candidate.ProductIds.Count == 0 && candidate.CategoryIds.Count == 0 && candidate.VendorIds.Count == 0)
        {
            Result<IReadOnlyList<Guid>> allProducts = await catalogApi.GetPromotionStoreProductIdsAsync(
                request.CustomerId, request.StoreId, request.UserId, cancellationToken);
            if (allProducts.IsFailure)
            {
                return Result.Failure<MobilePromotionProductsResponse>(allProducts.Error);
            }
            ids = [.. allProducts.Value.Distinct().OrderBy(id => id)];
        }
        else
        {
            ids = [.. explicitScope.Value.Distinct().OrderBy(id => id)];
        }

        var nameMap = new Dictionary<Guid, string>();
        if (term.Length > 0 && ids.Length > 0)
        {
            IReadOnlyList<ProductLookupDto> searched = await catalogClient.GetProductsAsync(ids, cancellationToken);
            foreach (ProductLookupDto product in searched)
            {
                nameMap[product.Id] = product.Name ?? string.Empty;
            }

            ids =
            [
                .. ids.Where(id =>
                    id.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                    || (nameMap.TryGetValue(id, out string? name)
                        && name.Contains(term, StringComparison.OrdinalIgnoreCase)))
            ];
        }

        int offset = (page - 1) * pageSize;
        var sourcePage = new PaginatedResult<Guid>(
            offset >= ids.Length ? [] : [.. ids.Skip(offset).Take(pageSize)],
            page,
            pageSize,
            ids.Length);

        if (term.Length == 0)
        {
            IReadOnlyList<ProductLookupDto> names = await catalogClient.GetProductsAsync(
                sourcePage.Items, cancellationToken);
            nameMap = names
                .GroupBy(item => item.Id)
                .ToDictionary(group => group.Key, group => group.First().Name ?? string.Empty);
        }
        PromotionDiscoveryResponse discovery = PromotionDiscoveryMapper.ToResponse(candidate, now.AddDays(3));
        bool multiTier = candidate.Tiers.Count > 1;
        return new MobilePromotionProductsResponse(
            candidate.Scheme.Id,
            candidate.Scheme.Name,
            discovery.Description,
            candidate.Scheme.Category.ToString(),
            candidate.Scheme.StartsAtUtc,
            candidate.Scheme.EndsAtUtc,
            discovery.DiscountType,
            multiTier ? 0m : discovery.DiscountValue,
            new PaginatedResult<MobilePromotionProductResponse>(
                [.. sourcePage.Items.Select(id => new MobilePromotionProductResponse(
                    id, nameMap.GetValueOrDefault(id) ?? string.Empty))],
                sourcePage.Page,
                sourcePage.PageSize,
                sourcePage.TotalCount));
    }

    private async Task<Result<IReadOnlyList<Guid>>> LoadExplicitScopeAsync(
        GetMobilePromotionProductsQuery request,
        DiscountCandidate candidate,
        CancellationToken cancellationToken)
    {
        Guid[] productIds = [.. candidate.ProductIds.Where(id => id != Guid.Empty)];
        if (productIds.Length > 0)
        {
            Result<IReadOnlyList<Guid>> scoped = await catalogApi.GetPromotionScopedProductIdsAsync(
                productIds, request.CustomerId, request.StoreId, request.UserId, cancellationToken);
            if (scoped.IsFailure)
            {
                return Result.Failure<IReadOnlyList<Guid>>(scoped.Error);
            }
            productIds = [.. scoped.Value];
        }

        if (productIds.Length == 0 && candidate.CategoryIds.Count > 0)
        {
            Result<IReadOnlyList<Guid>> scoped = await catalogApi.GetPromotionCategoryProductIdsAsync(
                [.. candidate.CategoryIds], request.CustomerId, request.StoreId, request.UserId, cancellationToken);
            if (scoped.IsFailure)
            {
                return Result.Failure<IReadOnlyList<Guid>>(scoped.Error);
            }
            productIds = [.. scoped.Value];
        }

        Result<IReadOnlyList<CustomerStoreVendorBranch>> mappings =
            await customerApi.GetStoreVendorBranchesAsync(request.StoreId, cancellationToken);
        if (mappings.IsFailure)
        {
            return Result.Failure<IReadOnlyList<Guid>>(mappings.Error);
        }

        var branchByVendor = mappings.Value
            .Where(branch => branch.VendorId != Guid.Empty && branch.VendorBranchId != Guid.Empty)
            .GroupBy(branch => branch.VendorId)
            .ToDictionary(group => group.Key, group => group.Select(branch => branch.VendorBranchId).Distinct().ToArray())
            .Where(pair => pair.Value.Length == 1)
            .ToDictionary(pair => pair.Key, pair => pair.Value[0]);
        if (mappings.Value.GroupBy(branch => branch.VendorId).Any(group => group.Select(branch => branch.VendorBranchId).Distinct().Skip(1).Any()))
        {
            return Result.Failure<IReadOnlyList<Guid>>(
                Error.Problem("Engagement.OrderableBranchAmbiguous", "برای یک تامین کننده بیش از یک شعبه به این فروشگاه متصل است."));
        }

        if (branchByVendor.Count == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        if (productIds.Length == 0 && candidate.VendorIds.Count > 0)
        {
            Result<IReadOnlyList<CatalogProductLookupItem>> owned =
                await catalogApi.LookupActiveOwnedProductsAsync([.. candidate.VendorIds], cancellationToken);
            if (owned.IsFailure)
            {
                return Result.Failure<IReadOnlyList<Guid>>(owned.Error);
            }

            productIds = [.. owned.Value.Select(item => item.Id).Distinct()];
        }

        if (productIds.Length == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        Result<IReadOnlyList<CatalogProductLookupItem>> owners =
            await catalogApi.LookupProductsResultAsync(productIds, cancellationToken);
        if (owners.IsFailure)
        {
            return Result.Failure<IReadOnlyList<Guid>>(owners.Error);
        }

        PricingSupplyPair[] pairs =
        [
            .. owners.Value
                .Where(item => item.IsActive
                    && item.VendorId is Guid ownerId
                    && ownerId != Guid.Empty
                    && branchByVendor.ContainsKey(ownerId)
                    && (candidate.VendorIds.Count == 0 || candidate.VendorIds.Contains(ownerId)))
                .Select(item =>
                {
                    Guid ownerId = item.VendorId.GetValueOrDefault();
                    return new PricingSupplyPair(item.Id, branchByVendor[ownerId], ownerId);
                })
        ];
        if (pairs.Length == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        Result<IReadOnlyList<PricingSupplyOffer>> offers =
            await pricingApi.ResolveActiveSupplyPairsAsync(pairs, cancellationToken);
        if (offers.IsFailure)
        {
            return Result.Failure<IReadOnlyList<Guid>>(offers.Error);
        }

        return offers.Value
            .Where(offer => offer.Status == "active" && offer.VendorProductId != Guid.Empty)
            .Select(offer => offer.ProductId)
            .Distinct()
            .ToArray();
    }
}
