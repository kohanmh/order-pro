using OrderPro.Modules.Catalog.Application.ProductStockAlerts.Queries;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.HomepageSections;
using OrderPro.Modules.Catalog.Domain.HomepageSections.HomepageAudienceRestrictions;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Search;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;

internal sealed class GetProductsQueryHandler(
    IProductListingQueryRepository repository,
    IProductCardQueryRepository productCards,
    IIdentityCategoryGrantApi identityApi,
    ICustomerStoreAccessApi customerApi,
    ICustomerDirectoryApi customerDirectory,
    IPricingQueryApi pricingApi,
    IStorefrontProductPricing storefrontPricing,
    IInventoryAvailabilityApi inventoryApi,
    IProductStockAlertQueryRepository productStockAlerts,
    IStorageProvider storage,
    ILogger<GetProductsQueryHandler> logger)
    : IQueryHandler<GetProductsQuery, PaginatedResult<GetProductsItemResponse>>
{
    public async Task<Result<PaginatedResult<GetProductsItemResponse>>> Handle(
        GetProductsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string rawTerm) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm,
            defaultPageSize: 25);

        string term = ProductSearchSynonyms.Rewrite(rawTerm);
        if (term.Length == 0)
        {
            term = rawTerm;
        }

        string normalized = CatalogProductComposer.SearchName(term);
        if (normalized.Length == 1)
        {
            return EmptyPage(page, pageSize);
        }

        Guid[] selectedVendorIds = [.. (request.VendorIds ?? []).Where(id => id != Guid.Empty).Distinct()];
        Guid? vendorId = selectedVendorIds.Length == 1 ? selectedVendorIds[0] : null;
        Task<Result<CatalogStorefrontContext?>> storefrontTask = CatalogStorefrontScope.ResolveAsync(
            customerApi,
            request.UserId,
            request.CustomerId,
            request.StoreId,
            cancellationToken);
        Result<CatalogStorefrontContext?> storefront = await storefrontTask;
        if (storefront.IsFailure)
        {
            return Result.Failure<PaginatedResult<GetProductsItemResponse>>(storefront.Error);
        }

        if (storefront.Value is null && (request.StoreId != Guid.Empty || selectedVendorIds.Length > 0))
        {
            return EmptyPage(page, pageSize);
        }

        bool includeCatalogPreview = storefront.Value is not null && CatalogVendorPreview.CanShow(
            request.VisitorVendorBranchId, request.VisitorProductIds);

        Guid[]? sectionProductIds = null;
        bool filterByTimedDiscount = false;
        if (request.SectionId is Guid sectionId)
        {
            (SectionRow? section, IReadOnlyList<RestrictionRow> sectionRestrictions) =
                await repository.LoadSectionAsync(sectionId, DateTime.UtcNow, cancellationToken);
            if (section is null)
            {
                return EmptyPage(page, pageSize);
            }

            bool isTimedOffersSection = string.Equals(
                section.DisplayType,
                HomepageDisplayType.TimedOffers.ToString(),
                StringComparison.OrdinalIgnoreCase);

            if (!HomepageDashboardPolicy.AudienceMatches(
                    section.Id,
                    sectionRestrictions.Select(row => HomepageAudienceRestriction.Create(
                        row.SectionId,
                        Enum.Parse<HomepageAudienceKind>(row.Kind, true),
                        row.AudienceId)).ToArray(),
                    request.CustomerId,
                    storefront.Value?.CustomerCategoryIds ?? [],
                    storefront.Value?.StoreCategoryIds ?? []))
            {
                return EmptyPage(page, pageSize);
            }

            sectionProductIds = await repository.LoadCuratedSectionIdsAsync(sectionId, cancellationToken);

            // Explicit products define membership. Timed discounts filter auto-populated sections.
            filterByTimedDiscount = isTimedOffersSection && sectionProductIds.Length == 0;

            if (sectionProductIds.Length == 0 && section.CategoryId is Guid categoryId)
            {
                IReadOnlyList<CategoryTreeRow> sectionTree = await productCards.LoadCategoryTreeAsync(cancellationToken);
                CategoryTreeRow? category = sectionTree.FirstOrDefault(row => row.Id == categoryId && row.IsActive);
                if (category is null)
                {
                    return EmptyPage(page, pageSize);
                }

                HashSet<Guid> descendants = CatalogProductComposer.Descendants(
                    [.. sectionTree.Where(row => row.IsActive)], category.Slug);
                if (descendants.Count > 0)
                {
                    sectionProductIds = await repository.LoadSectionCategoryProductIdsAsync(
                        [.. descendants], cancellationToken);
                }
            }

            sectionProductIds ??= [];
            if (sectionProductIds.Length == 0)
            {
                if (!isTimedOffersSection || section.CategoryId.HasValue)
                {
                    return EmptyPage(page, pageSize);
                }

                // A TimedOffers section without explicit products or a category
                // discovers its members from the active timed discounts below.
                sectionProductIds = null;
            }
        }

        Guid[]? categoryIds = null;
        IReadOnlyList<CategoryTreeRow>? categoryTree = null;
        string? categoryKey = string.IsNullOrWhiteSpace(request.CategorySlug)
            ? null
            : request.CategorySlug.Trim();
        if (categoryKey is not null)
        {
            categoryTree = await productCards.LoadCategoryTreeAsync(cancellationToken);
            HashSet<Guid> descendants = CatalogProductComposer.Descendants(
                [.. categoryTree.Where(category => category.IsActive)], categoryKey);
            if (descendants.Count == 0)
            {
                return EmptyPage(page, pageSize);
            }

            categoryIds = [.. descendants];
        }

        HashSet<Guid>? allowed = null;
        if (request.UserId != Guid.Empty)
        {
            Result<IdentityProductCategoryGrant> grant =
                await identityApi.GetUserProductCategoryGrantAsync(request.UserId, cancellationToken);
            if (grant.IsFailure)
            {
                return EmptyPage(page, pageSize);
            }

            if (grant.Value.Restricted)
            {
                categoryTree ??= await productCards.LoadCategoryTreeAsync(cancellationToken);
                allowed = UserCategoryScope.Expand(categoryTree, grant.Value.CategoryIds);
            }
        }

        if (allowed is not null)
        {
            categoryIds = categoryIds is null ? [.. allowed] : [.. categoryIds.Where(allowed.Contains)];
            if (categoryIds.Length == 0)
            {
                return EmptyPage(page, pageSize);
            }
        }

        Guid[] selectedBrandIds = [.. (request.BrandIds ?? []).Where(id => id != Guid.Empty).Distinct()];
        bool sortByPrice = string.Equals(request.SortBy, "price", StringComparison.OrdinalIgnoreCase);
        bool sortPriceDescending = string.Equals(request.SortDirection, "desc", StringComparison.OrdinalIgnoreCase);

        bool hasSearch = normalized.Length > 0;
        bool hasBrand = selectedBrandIds.Length > 0;
        var filter = new ProductListingFilter(
            normalized, term.Trim(), categoryIds, selectedBrandIds, selectedVendorIds,
            request.VisitorProductIds, sectionProductIds, sortByPrice, sortPriceDescending,
            (page - 1) * pageSize, pageSize, storefront.Value, RequiresCurrentScope: allowed is not null);

        int? candidateTotalCount = null;
        Guid[]? eligibleProductIds = null;
        bool verifiedCatalogFilterIds = false;
        if (storefront.Value is not null)
        {
            var eligibilityTimer = Stopwatch.StartNew();
            Guid[]? candidateProductIds = null;
            long candidateElapsedMs = 0;
            if (includeCatalogPreview || categoryIds is not null || hasSearch || hasBrand
                || selectedVendorIds.Length > 0 || request.VisitorProductIds is not null
                || request.SectionId is not null)
            {
                candidateProductIds = await repository.LoadCandidateIdsAsync(filter, cancellationToken, optimizeCategory: true);
                verifiedCatalogFilterIds = true;
                candidateElapsedMs = eligibilityTimer.ElapsedMilliseconds;
                if (candidateProductIds.Length == 0)
                {
                    if (logger.IsEnabled(LogLevel.Information))
                    {
                        logger.LogInformation(
                            "Catalog product eligibility: Candidates={Candidates}, Eligible=0, CandidateMs={CandidateMs}, EligibilityMs=0",
                            0, candidateElapsedMs);
                    }
                    return EmptyPage(page, pageSize);
                }
            }

            if (includeCatalogPreview && candidateProductIds is not null)
            {
                eligibleProductIds = candidateProductIds;
            }
            else
            {
                Result<Guid[]> eligibleResult = await storefrontPricing.EligibleProductIdsAsync(
                    storefront.Value.StoreId,
                    vendorId,
                    request.VisitorVendorBranchId,
                    candidateProductIds,
                    request.VisitorProductIds,
                    cancellationToken);
                if (eligibleResult.IsFailure)
                {
                    return Result.Failure<PaginatedResult<GetProductsItemResponse>>(eligibleResult.Error);
                }

                eligibleProductIds = eligibleResult.Value;
            }
            if (candidateProductIds is not null && !includeCatalogPreview)
            {
                eligibleProductIds = CatalogCandidateIntersection.Apply(candidateProductIds, eligibleProductIds);
            }

            if (filterByTimedDiscount)
            {
                Result<Guid[]> discountedEligible = await DiscountedProductIdsAsync(
                    request,
                    storefront.Value,
                    vendorId,
                    eligibleProductIds,
                    cancellationToken);
                if (discountedEligible.IsFailure)
                {
                    return Result.Failure<PaginatedResult<GetProductsItemResponse>>(discountedEligible.Error);
                }

                eligibleProductIds = discountedEligible.Value;
                filter = filter with { DiscountedIds = eligibleProductIds };
            }

            if (candidateProductIds is not null)
            {
                candidateTotalCount = eligibleProductIds.Length;
            }
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "Catalog product eligibility: Candidates={Candidates}, Eligible={Eligible}, CandidateMs={CandidateMs}, EligibilityMs={EligibilityMs}",
                    candidateProductIds?.Length, eligibleProductIds.Length, candidateElapsedMs,
                    eligibilityTimer.ElapsedMilliseconds - candidateElapsedMs);
            }
            if (eligibleProductIds.Length == 0)
            {
                return EmptyPage(page, pageSize);
            }

            filter = filter with { StoreProductIds = eligibleProductIds };
        }

        if (filterByTimedDiscount && eligibleProductIds is null)
        {
            Guid[] sectionCandidates = await repository.LoadCandidateIdsAsync(filter, cancellationToken);
            Result<Guid[]> discountedLookup = await DiscountedProductIdsAsync(
                request,
                storefront.Value,
                vendorId,
                sectionCandidates,
                cancellationToken);
            if (discountedLookup.IsFailure)
            {
                return Result.Failure<PaginatedResult<GetProductsItemResponse>>(discountedLookup.Error);
            }

            Guid[] discountedProductIds = discountedLookup.Value;
            filter = filter with { DiscountedIds = discountedProductIds };
            if (discountedProductIds.Length == 0)
            {
                return EmptyPage(page, pageSize);
            }
        }

        if (eligibleProductIds is not null)
        {
            // The storefront list is ordered globally (stock group, then the
            // selected sort, then ProductId) over the whole eligible set
            // before paging, for every sort including price.
            return await OrderedStorefrontPageAsync(
                request,
                storefront.Value!,
                vendorId,
                eligibleProductIds,
                filter,
                sortByPrice,
                sortPriceDescending,
                page,
                pageSize,
                verifiedCatalogFilterIds,
                selectedVendorIds,
                includeCatalogPreview,
                cancellationToken);
        }

        var countTimer = Stopwatch.StartNew();
        int totalCount = candidateTotalCount ?? await repository.CountAsync(filter, cancellationToken);
        long countElapsedMs = countTimer.ElapsedMilliseconds;

        var pageTimer = Stopwatch.StartNew();
        IReadOnlyList<GetProductsRow> rows = await repository.LoadPageAsync(filter, cancellationToken);
        long pageElapsedMs = pageTimer.ElapsedMilliseconds;
        var detailTimer = Stopwatch.StartNew();
        StoreProductScope? storeBranchProducts = null;
        if (storefront.Value is not null && rows.Count > 0)
        {
            Result<StoreProductScope> pageScope = await storefrontPricing.ResolveScopeAsync(
                storefront.Value.StoreId, vendorId, request.VisitorVendorBranchId,
                [.. rows.Select(row => row.Id)], request.VisitorProductIds, cancellationToken);
            if (pageScope.IsFailure)
            {
                return Result.Failure<PaginatedResult<GetProductsItemResponse>>(pageScope.Error);
            }

            storeBranchProducts = pageScope.Value;
        }
        long scopeMs = detailTimer.ElapsedMilliseconds;
        IReadOnlyList<ProductCardResponse> cards =
            await GetProductsComposer.ComposeAsync(repository, request.UserId, rows, storage, cancellationToken);
        long composeMs = detailTimer.ElapsedMilliseconds - scopeMs;
        cards = await storefrontPricing.ApplyAsync(
            cards,
            storefront.Value,
            storeBranchProducts ?? StoreProductScope.Empty,
            request.CustomerId,
            request.StoreId,
            vendorId,
            quantities: null,
            cancellationToken);
        long pricingMs = detailTimer.ElapsedMilliseconds - scopeMs - composeMs;

        if (storefront.Value is not null)
        {
            Result<IReadOnlyList<ProductCardResponse>> stockedCards = await StorefrontStock.ApplyAsync(
                inventoryApi, storefront.Value.StoreId, cards, cancellationToken);
            if (stockedCards.IsFailure)
            {
                return Result.Failure<PaginatedResult<GetProductsItemResponse>>(stockedCards.Error);
            }

            cards = stockedCards.Value;
        }

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Catalog product page: Rows={Rows}, CountSource={CountSource}, CountMs={CountMs}, PageMs={PageMs}, ScopeMs={ScopeMs}, ComposeMs={ComposeMs}, PricingMs={PricingMs}, InventoryMs={InventoryMs}",
                rows.Count, candidateTotalCount.HasValue ? "Candidates" : "Sql",
                countElapsedMs, pageElapsedMs, scopeMs, composeMs, pricingMs,
                detailTimer.ElapsedMilliseconds - scopeMs - composeMs - pricingMs);
        }

        IReadOnlySet<Guid> pendingAlertVendorProductIds = await LoadPendingAlertVendorProductIdsAsync(
            request, cards, cancellationToken);

        return ToPage(cards, page, pageSize, totalCount,
            pendingAlertVendorProductIds,
            storefront.Value is null ? ProductAccessRequestState.ActivationRequired : ProductAccessRequestState.Active);
    }

    /// <summary>
    /// Storefront category page with the global stock-first ordering: the whole
    /// eligible set is ordered (stock group, selected sort, ProductId) before
    /// paging; only the page slice is composed and priced.
    /// </summary>
    private async Task<Result<PaginatedResult<GetProductsItemResponse>>> OrderedStorefrontPageAsync(
        GetProductsQuery request,
        CatalogStorefrontContext storefront,
        Guid? vendorId,
        Guid[] eligibleProductIds,
        ProductListingFilter filter,
        bool sortByPrice,
        bool sortPriceDescending,
        int page,
        int pageSize,
        bool verifiedCatalogFilterIds,
        Guid[] selectedVendorIds,
        bool includeCatalogPreview,
        CancellationToken cancellationToken)
    {
        var orderTimer = Stopwatch.StartNew();
        // Once candidateSql has applied the complete Catalog filter set, the
        // server-owned intersection is the filter for both reads. This avoids
        // evaluating ProductCategories again in lightSql and dataSql.
        IReadOnlyList<StorefrontOrderRow> orderRows =
            await repository.LoadRankingRowsAsync(filter, verifiedCatalogFilterIds, cancellationToken);
        long lightMs = orderTimer.ElapsedMilliseconds;
        int totalCount = orderRows.Count;
        if (totalCount == 0)
        {
            return EmptyPage(page, pageSize);
        }

        Result<StoreProductScope> resolvedScope = await storefrontPricing.ResolveScopeAsync(
            storefront.StoreId, vendorId, request.VisitorVendorBranchId,
            eligibleProductIds, request.VisitorProductIds, cancellationToken);
        if (resolvedScope.IsFailure)
        {
            return Result.Failure<PaginatedResult<GetProductsItemResponse>>(resolvedScope.Error);
        }

        StoreProductScope scope = resolvedScope.Value.RestrictToVendors(selectedVendorIds.ToHashSet());
        long scopeMs = orderTimer.ElapsedMilliseconds - lightMs;
        Result<IReadOnlyList<ProductCardResponse>> rankedLookup = await StorefrontStock.ForRankingAsync(
            inventoryApi, pricingApi, storefront, scope,
            [.. orderRows.Select(row => new ProductCardResponse
            {
                Id = row.Id,
                MinOrderQuantity = row.MinOrderQuantity,
                MaxOrderQuantity = row.MaxOrderQuantity,
                PackSize = row.PackSize,
                FirstValidOrderQuantity = Product.FirstPackMultiple(row.MinOrderQuantity, Math.Max(1, row.PackSize))
            })],
            cancellationToken);
        if (rankedLookup.IsFailure)
        {
            return Result.Failure<PaginatedResult<GetProductsItemResponse>>(rankedLookup.Error);
        }

        IReadOnlyList<ProductCardResponse> rankedStock = rankedLookup.Value;
        var stockGroups = rankedStock.ToDictionary(
            card => card.Id,
            card => StorefrontOrdering.StockGroup(card.InStock));
        long stockMs = orderTimer.ElapsedMilliseconds - lightMs - scopeMs;
        Guid[] orderedIds = StorefrontOrdering.Order(
            orderRows, stockGroups, sortByPrice, sortPriceDescending);
        long sortMs = orderTimer.ElapsedMilliseconds - lightMs - scopeMs - stockMs;

        Guid[] pageIds = [.. orderedIds.Skip((page - 1) * pageSize).Take(pageSize)];
        if (pageIds.Length == 0)
        {
            return EmptyPage(page, pageSize, totalCount);
        }

        HashSet<Guid> pageIdSet = pageIds.ToHashSet();
        filter = filter with { StoreProductIds = pageIds, Offset = 0 };
        var detailTimer = Stopwatch.StartNew();
        IReadOnlyList<GetProductsRow> rows = await repository.LoadRankedPageAsync(
            filter, verifiedCatalogFilterIds, cancellationToken);
        long pageReadMs = detailTimer.ElapsedMilliseconds;
        long orderMs = orderTimer.ElapsedMilliseconds;
        StoreProductScope pageScope = ScopeForPage(scope, pageIdSet);
        IReadOnlyList<ProductCardResponse> cards =
            await GetProductsComposer.ComposeAsync(repository, request.UserId, rows, storage, cancellationToken);
        IReadOnlyList<ProductCardResponse> catalogCards = cards;
        long composeMs = detailTimer.ElapsedMilliseconds - pageReadMs;
        cards = await storefrontPricing.ApplyAsync(
            cards,
            storefront,
            pageScope,
            request.CustomerId,
            request.StoreId,
            vendorId,
            quantities: null,
            cancellationToken);
        long pricingMs = detailTimer.ElapsedMilliseconds - pageReadMs - composeMs;

        Result<IReadOnlyList<ProductCardResponse>> pageStock = await StorefrontStock.ApplyAsync(
            inventoryApi, storefront.StoreId, cards, cancellationToken);
        if (pageStock.IsFailure)
        {
            return Result.Failure<PaginatedResult<GetProductsItemResponse>>(pageStock.Error);
        }

        List<ProductCardResponse> stocked = [.. pageStock.Value];

        IReadOnlyDictionary<Guid, Guid> previewOwners = new Dictionary<Guid, Guid>();
        if (includeCatalogPreview)
        {
            HashSet<Guid> pricedIds = [.. stocked.Select(card => card.Id)];
            previewOwners = rows
                .Where(row => !pricedIds.Contains(row.Id) && row.VendorId.HasValue)
                .ToDictionary(row => row.Id, row => row.VendorId.GetValueOrDefault());
            stocked.AddRange(catalogCards.Where(card => previewOwners.ContainsKey(card.Id))
                .Select(card => CatalogVendorPreview.Card(card, previewOwners[card.Id])));
        }

        // Rows come back in name order; the response must keep the global order.
        var orderIndex = pageIds
            .Select((id, index) => (id, index))
            .ToDictionary(pair => pair.id, pair => pair.index);
        stocked.Sort((left, right) => orderIndex.GetValueOrDefault(left.Id, int.MaxValue)
            .CompareTo(orderIndex.GetValueOrDefault(right.Id, int.MaxValue)));

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Catalog product ordering: Eligible={Eligible}, InStock={InStock}, OutOfStock={OutOfStock}, OrderMs={OrderMs}, LightSqlMs={LightSqlMs}, ScopeMs={ScopeMs}, StockMs={StockMs}, SortMs={SortMs}, PageSqlMs={PageSqlMs}, PageRows={PageRows}, ComposeMs={ComposeMs}, PricingMs={PricingMs}",
                totalCount,
                stockGroups.Values.Count(group => group == StorefrontOrdering.InStockGroup),
                stockGroups.Values.Count(group => group == StorefrontOrdering.OutOfStockGroup),
                orderMs,
                lightMs,
                scopeMs,
                stockMs,
                sortMs,
                pageReadMs,
                stocked.Count,
                composeMs,
                pricingMs);
        }

        IReadOnlySet<Guid> pendingAlertVendorProductIds = await LoadPendingAlertVendorProductIdsAsync(
            request, stocked, cancellationToken);

        IReadOnlyDictionary<Guid, ProductAccessRequestState> previewStates = await CatalogVendorPreview.AccessStatesAsync(
            customerApi, customerDirectory, pricingApi, storefront, previewOwners.Values, cancellationToken);
        return new PaginatedResult<GetProductsItemResponse>(
            [.. stocked.Select(card => GetProductsItemResponse.From(
                card,
                previewOwners.TryGetValue(card.Id, out Guid owner) ? previewStates[owner] : ProductAccessRequestState.Active,
                CatalogStockAlert.Resolve(card, pendingAlertVendorProductIds)))],
            page, pageSize, totalCount);
    }

    private async Task<Result<Guid[]>> DiscountedProductIdsAsync(
        GetProductsQuery request,
        CatalogStorefrontContext? storefront,
        Guid? vendorId,
        IReadOnlyCollection<Guid> candidateProductIds,
        CancellationToken cancellationToken)
    {
        var discountedProductIds = new List<Guid>();
        foreach (Guid[] productBatch in candidateProductIds.Chunk(100))
        {
            IReadOnlyList<GetProductsRow> rows = await repository.LoadActiveByIdsAsync(
                productBatch,
                cancellationToken);
            IReadOnlyList<ProductCardResponse> cards = await GetProductsComposer.ComposeAsync(
                repository,
                request.UserId,
                rows,
                storage,
                cancellationToken);
            StoreProductScope scope = StoreProductScope.Empty;
            if (request.StoreId != Guid.Empty)
            {
                Result<StoreProductScope> batchScope = await storefrontPricing.ResolveScopeAsync(
                    request.StoreId,
                    vendorId,
                    request.VisitorVendorBranchId,
                    productBatch,
                    request.VisitorProductIds,
                    cancellationToken);
                if (batchScope.IsFailure)
                {
                    return Result.Failure<Guid[]>(batchScope.Error);
                }

                scope = batchScope.Value;
            }
            IReadOnlyList<ProductCardResponse> priced = await storefrontPricing.ApplyAsync(
                cards,
                storefront,
                scope,
                request.CustomerId,
                request.StoreId,
                vendorId,
                quantities: null,
                cancellationToken);

            discountedProductIds.AddRange(priced
                .Where(card => card.HasTimedDiscount)
                .Select(card => card.Id));
        }

        return Result.Success<Guid[]>([.. discountedProductIds.Distinct()]);
    }

    private static StoreProductScope ScopeForPage(
        StoreProductScope scope,
        HashSet<Guid> pageIdSet) =>
        new(
            [.. scope.ProductIds.Where(pageIdSet.Contains)],
            [
                .. scope.Branches
                    .Select(branch => new StoreBranchProducts(
                        branch.VendorBranchId,
                        [.. branch.ProductIds.Where(pageIdSet.Contains)]))
                    .Where(branch => branch.ProductIds.Count > 0)
            ],
            [.. scope.Offers.Where(offer => pageIdSet.Contains(offer.ProductId))]);

    private static PaginatedResult<GetProductsItemResponse> EmptyPage(
        int page,
        int pageSize,
        int totalCount = 0) =>
        new([], page, pageSize, totalCount);

    private static PaginatedResult<GetProductsItemResponse> ToPage(
        IReadOnlyList<ProductCardResponse> cards,
        int page,
        int pageSize,
        int totalCount,
        IReadOnlySet<Guid> pendingAlertVendorProductIds,
        ProductAccessRequestState accessRequestState) =>
        new(
            [.. cards.Select(card => GetProductsItemResponse.From(
                card,
                accessRequestState,
                CatalogStockAlert.Resolve(card, pendingAlertVendorProductIds)))],
            page,
            pageSize,
            totalCount);

    private async Task<IReadOnlySet<Guid>> LoadPendingAlertVendorProductIdsAsync(
        GetProductsQuery request,
        IReadOnlyList<ProductCardResponse> cards,
        CancellationToken cancellationToken)
    {
        Guid[] vendorProductIds =
        [
            .. cards
                .Select(CatalogStockAlert.EligibleVendorProductId)
                .OfType<Guid>()
                .Distinct()
        ];

        return await productStockAlerts.GetPendingVendorProductIdsAsync(
            request.UserId,
            request.CustomerId,
            request.StoreId,
            vendorProductIds,
            cancellationToken);
    }

    internal sealed record SectionRow(
        Guid Id,
        string Title,
        string DisplayType,
        Guid? CategoryId,
        int SortOrder,
        int MaxProducts,
        DateTime? StartsAtUtc,
        DateTime? EndsAtUtc);

    internal sealed record RestrictionRow(Guid SectionId, string Kind, Guid AudienceId);
}
