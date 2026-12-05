using System.Data.Common;
using System.Diagnostics;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;

internal sealed class GetProductsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IIdentityApi identityApi,
    ICustomerApi customerApi,
    IPricingApi pricingApi,
    IStorefrontProductPricing storefrontPricing,
    IInventoryApi inventoryApi,
    IStorageProvider storage,
    ILogger<GetProductsQueryHandler> logger)
    : IQueryHandler<GetProductsQuery, PaginatedResult<GetProductsItemResponse>>
{
    private const string BaseSql =
        """
        FROM [catalog].Products AS p
        WHERE p.IsActive = 1
            AND (
                @HasSearch = 0
                OR p.Sku LIKE @SkuPrefix + '%'
                OR p.Barcode LIKE @BarcodePrefix + '%'
                OR p.SearchName LIKE @Normalized + '%'
                OR (@UseContains = 1 AND p.SearchName LIKE '%' + @Normalized + '%')
                OR EXISTS (
                    SELECT 1
                    FROM [catalog].Brands AS b
                    WHERE b.Id = p.BrandId
                        AND b.IsActive = 1
                        AND (
                            b.Name LIKE @RawTerm + '%'
                            OR b.SearchName LIKE @Normalized + '%'
                        )
                )
                OR EXISTS (
                    SELECT 1
                    FROM [catalog].ProductCategories AS pc
                    INNER JOIN [catalog].Categories AS c ON c.Id = pc.CategoryId
                    WHERE pc.ProductId = p.Id
                        AND c.IsActive = 1
                        AND (
                            c.Name LIKE @RawTerm + '%'
                            OR c.SearchName LIKE @Normalized + '%'
                        )
                )
            )
            AND (
                @HasCategory = 0
                OR EXISTS (
                    SELECT 1
                    FROM [catalog].ProductCategories AS pc
                    WHERE pc.ProductId = p.Id
                        AND pc.CategoryId IN (SELECT CAST([value] AS uniqueidentifier) FROM OPENJSON(@CategoryIds))
                )
            )
            AND (
                @HasBrand = 0
                OR EXISTS (
                    SELECT 1
                    FROM [catalog].Brands AS b
                    WHERE b.Id = p.BrandId AND b.IsActive = 1 AND b.Slug = @BrandSlug
                )
            )
            AND (
                (@PreviewVendorId IS NOT NULL AND p.VendorID = @PreviewVendorId)
                OR (@PreviewVendorId IS NULL AND (
                    @HasVendor = 0
                    OR p.Id IN (SELECT CAST([value] AS uniqueidentifier) FROM OPENJSON(@VendorProductIds))
                ))
            )
            AND (
                @HasStoreBranchProducts = 0
                OR p.Id IN (SELECT CAST([value] AS uniqueidentifier) FROM OPENJSON(@StoreBranchProductIds))
            )
            AND (
                @HasVisitorProducts = 0
                OR p.Id IN (SELECT CAST([value] AS uniqueidentifier) FROM OPENJSON(@VisitorProductIds))
            )
            AND (
                @ApplyAudience = 0
                OR (
                    (
                        NOT EXISTS (
                            SELECT 1
                            FROM [catalog].ProductAudienceRestrictions AS par
                            WHERE par.ProductId = p.Id AND par.Kind = N'CustomerCategory'
                        )
                        OR EXISTS (
                            SELECT 1
                            FROM [catalog].ProductAudienceRestrictions AS par
                            WHERE par.ProductId = p.Id
                                AND par.Kind = N'CustomerCategory'
                                AND par.AudienceId IN (SELECT CAST([value] AS uniqueidentifier) FROM OPENJSON(@CustomerCategoryIds))
                        )
                    )
                    AND (
                        NOT EXISTS (
                            SELECT 1
                            FROM [catalog].ProductAudienceRestrictions AS par
                            WHERE par.ProductId = p.Id AND par.Kind = N'StoreCategory'
                        )
                        OR EXISTS (
                            SELECT 1
                            FROM [catalog].ProductAudienceRestrictions AS par
                            WHERE par.ProductId = p.Id
                                AND par.Kind = N'StoreCategory'
                                AND par.AudienceId IN (SELECT CAST([value] AS uniqueidentifier) FROM OPENJSON(@StoreCategoryIds))
                        )
                    )
                )
            )
        """;

    private const string ProductColumns =
        $"""
        p.[Id] AS {nameof(GetProductsRow.Id)},
        p.[Name] AS {nameof(GetProductsRow.Name)},
        p.[BrandId] AS {nameof(GetProductsRow.BrandId)},
        p.[TaxRateId] AS {nameof(GetProductsRow.TaxRateId)},
        p.[Unit] AS {nameof(GetProductsRow.Unit)},
        p.[MinOrderQuantity] AS {nameof(GetProductsRow.MinOrderQuantity)},
        p.[MaxOrderQuantity] AS {nameof(GetProductsRow.MaxOrderQuantity)},
        p.[PackSize] AS {nameof(GetProductsRow.PackSize)},
        p.[PiecesPerCarton] AS {nameof(GetProductsRow.PiecesPerCarton)},
        p.[BasePrice] AS {nameof(GetProductsRow.BasePrice)},
        p.[IsActive] AS {nameof(GetProductsRow.IsActive)},
        p.[IsFeatured] AS {nameof(GetProductsRow.IsFeatured)},
        p.[SortOrder] AS {nameof(GetProductsRow.SortOrder)},
        p.[UpdatedAtUtc] AS {nameof(GetProductsRow.UpdatedAtUtc)}
        """;

    public async Task<Result<PaginatedResult<GetProductsItemResponse>>> Handle(
        GetProductsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm,
            defaultPageSize: 25);

        string normalized = CatalogProductComposer.SearchName(term);
        if (normalized.Length == 1)
        {
            return EmptyPage(page, pageSize);
        }

        Guid? vendorId = request.VendorId is { } id && id != Guid.Empty ? id : null;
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

        if (request.StoreId != Guid.Empty && storefront.Value is null)
        {
            return EmptyPage(page, pageSize);
        }

        Guid? previewVendorId = storefront.Value is not null
            && vendorId is Guid selectedVendorId
            && request.VisitorVendorBranchId is null
            && request.VisitorProductIds is null
            && !await customerApi.IsVendorAssignedToStoreAsync(
                storefront.Value.StoreId, selectedVendorId, cancellationToken)
            ? vendorId
            : null;

        VendorBranchAccessRequestStatus? latestRequestStatus = null;
        if (previewVendorId is Guid previewVendor)
        {
            IReadOnlyList<Guid> activeVendors = await pricingApi.GetActiveVendorIdsAsync(
                [previewVendor], cancellationToken);
            if (!activeVendors.Contains(previewVendor))
            {
                return EmptyPage(page, pageSize);
            }

            latestRequestStatus = await customerApi.GetLatestVendorBranchAccessRequestStatusAsync(
                storefront.Value!.StoreId, storefront.Value.CustomerId, previewVendor, cancellationToken);
        }

        bool previewUnassignedVendor = previewVendorId.HasValue;
        Task<IReadOnlyList<Guid>>? vendorProductsTask = vendorId is Guid assignedVendor && !previewUnassignedVendor
            ? pricingApi.GetActiveProductIdsForVendorAsync(assignedVendor, cancellationToken)
            : null;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        Guid[]? categoryIds = null;
        IReadOnlyList<CategoryTreeRow>? categoryTree = null;
        string? categoryKey = string.IsNullOrWhiteSpace(request.CategorySlug)
            ? null
            : request.CategorySlug.Trim();
        if (categoryKey is not null)
        {
            const string treeSql = "SELECT Id, ParentId, Slug, IsActive FROM [catalog].Categories";
            categoryTree = (await connection.QueryAsync<CategoryTreeRow>(new CommandDefinition(
                treeSql, cancellationToken: cancellationToken))).AsList();
            HashSet<Guid> descendants = CatalogProductComposer.Descendants(
                [.. categoryTree.Where(category => category.IsActive)], categoryKey);
            if (descendants.Count == 0)
            {
                return EmptyPage(page, pageSize);
            }

            categoryIds = [.. descendants];
        }

        Result<HashSet<Guid>?> allowed = await UserCategoryScope.ExpandAsync(
            identityApi,
            connection,
            request.UserId,
            cancellationToken,
            categoryTree);
        if (allowed.IsFailure)
        {
            return Result.Failure<PaginatedResult<GetProductsItemResponse>>(allowed.Error);
        }

        if (allowed.Value is not null)
        {
            categoryIds = categoryIds is null ? [.. allowed.Value] : [.. categoryIds.Where(allowed.Value.Contains)];
            if (categoryIds.Length == 0)
            {
                return EmptyPage(page, pageSize);
            }
        }

        string? brandSlug = string.IsNullOrWhiteSpace(request.BrandSlug)
            ? null
            : request.BrandSlug.Trim().ToLowerInvariant();

        Guid[] vendorProductIds = [Guid.Empty];
        if (vendorProductsTask is not null)
        {
            IReadOnlyList<Guid> vendorProducts = await vendorProductsTask;
            if (vendorProducts.Count == 0)
            {
                return EmptyPage(page, pageSize);
            }

            vendorProductIds = [.. vendorProducts];
        }

        bool sortByPrice = string.Equals(request.SortBy, "price", StringComparison.OrdinalIgnoreCase);
        bool sortPriceDescending = string.Equals(request.SortDirection, "desc", StringComparison.OrdinalIgnoreCase);

        bool hasSearch = normalized.Length > 0;
        bool contains = normalized.Length >= 4;
        string skuPrefix = normalized.ToUpperInvariant();

        DynamicParameters parameters = new();
        parameters.Add("HasSearch", hasSearch ? 1 : 0);
        parameters.Add("SkuPrefix", skuPrefix);
        parameters.Add("BarcodePrefix", normalized);
        parameters.Add("Normalized", normalized);
        parameters.Add("RawTerm", term.Trim());
        parameters.Add("UseContains", contains ? 1 : 0);
        parameters.Add("HasCategory", categoryIds is not null ? 1 : 0);
        parameters.Add("CategoryIds", ToJsonIds(categoryIds));
        parameters.Add("HasBrand", brandSlug is not null ? 1 : 0);
        parameters.Add("BrandSlug", brandSlug ?? string.Empty);
        parameters.Add("HasVendor", vendorId is not null ? 1 : 0);
        parameters.Add("PreviewVendorId", previewVendorId, dbType: System.Data.DbType.Guid);
        parameters.Add("VendorProductIds", ToJsonIds(vendorProductIds));
        parameters.Add("HasStoreBranchProducts", 0);
        parameters.Add("StoreBranchProductIds", ToJsonIds(null));
        parameters.Add("HasVisitorProducts", request.VisitorProductIds is null ? 0 : 1);
        parameters.Add("VisitorProductIds", ToJsonIds(request.VisitorProductIds));
        parameters.Add("SortByPrice", sortByPrice ? 1 : 0);
        parameters.Add("SortPriceDescending", sortPriceDescending ? 1 : 0);
        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);
        parameters.Add("ApplyAudience", storefront.Value is null ? 0 : 1);
        parameters.Add("CustomerCategoryIds", ToJsonIds(storefront.Value?.CustomerCategoryIds));
        parameters.Add("StoreCategoryIds", ToJsonIds(storefront.Value?.StoreCategoryIds));

        int? candidateTotalCount = null;
        if (storefront.Value is not null && !previewUnassignedVendor)
        {
            var eligibilityTimer = Stopwatch.StartNew();
            Guid[]? candidateProductIds = null;
            long candidateElapsedMs = 0;
            if (categoryIds is not null || hasSearch || brandSlug is not null
                || vendorId is not null || request.VisitorProductIds is not null)
            {
                string candidateSql = "SELECT p.Id " + BaseSql + ";";
                candidateProductIds = (await connection.QueryAsync<Guid>(new CommandDefinition(
                    candidateSql, parameters, cancellationToken: cancellationToken))).ToArray();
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

            Guid[] eligibleProductIds = await storefrontPricing.EligibleProductIdsAsync(
                storefront.Value.StoreId,
                vendorId,
                request.VisitorVendorBranchId,
                candidateProductIds,
                request.VisitorProductIds,
                cancellationToken);
            // The candidate query already applied every Catalog filter. Pricing only narrows
            // that set to active offers in the allowed branches, so no second SQL count is needed.
            if (candidateProductIds is not null)
            {
                eligibleProductIds = CatalogCandidateIntersection.Apply(
                    candidateProductIds, eligibleProductIds);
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

            parameters.Add("HasStoreBranchProducts", 1);
            parameters.Add("StoreBranchProductIds", ToJsonIds(eligibleProductIds));
        }

        bool rankByStock = !sortByPrice && storefront.Value is not null && !previewUnassignedVendor;
        if (rankByStock)
        {
            return await RankStorefrontPageAsync(
                connection,
                request.UserId,
                storefront.Value!,
                request.CustomerId,
                request.VendorId,
                request.VisitorVendorBranchId,
                request.VisitorProductIds,
                parameters,
                candidateTotalCount,
                page,
                pageSize,
                cancellationToken);
        }

        var countTimer = Stopwatch.StartNew();
        const string countSql = "SELECT COUNT(*) " + BaseSql + ";";
        int totalCount = candidateTotalCount ?? await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(countSql, parameters, cancellationToken: cancellationToken));
        long countElapsedMs = countTimer.ElapsedMilliseconds;

        string dataSql =
            $"""
            SELECT
                {ProductColumns}
            {BaseSql}
            ORDER BY
                CASE WHEN @SortByPrice = 1 AND @SortPriceDescending = 1 THEN p.BasePrice END DESC,
                CASE WHEN @SortByPrice = 1 AND @SortPriceDescending = 0 THEN p.BasePrice END ASC,
                p.Name ASC,
                p.Id ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var pageTimer = Stopwatch.StartNew();
        List<GetProductsRow> rows = (await connection.QueryAsync<GetProductsRow>(
            new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).AsList();
        long pageElapsedMs = pageTimer.ElapsedMilliseconds;
        var detailTimer = Stopwatch.StartNew();
        StoreProductScope? storeBranchProducts = storefront.Value is null || rows.Count == 0 || previewUnassignedVendor
            ? null
            : await storefrontPricing.ResolveScopeAsync(
                storefront.Value.StoreId, vendorId, request.VisitorVendorBranchId,
                [.. rows.Select(row => row.Id)], request.VisitorProductIds, cancellationToken);
        long scopeMs = detailTimer.ElapsedMilliseconds;
        IReadOnlyList<ProductCardResponse> cards =
            await GetProductsComposer.ComposeAsync(connection, request.UserId, rows, storage);
        long composeMs = detailTimer.ElapsedMilliseconds - scopeMs;
        if (previewVendorId is Guid productVendor)
        {
            return ToPreviewPage(cards, productVendor, page, pageSize, totalCount, latestRequestStatus);
        }

        cards = await storefrontPricing.ApplyAsync(
            cards,
            storefront.Value,
            storeBranchProducts ?? StoreProductScope.Empty,
            request.CustomerId,
            request.StoreId,
            request.VendorId,
            quantities: null,
            cancellationToken);
        long pricingMs = detailTimer.ElapsedMilliseconds - scopeMs - composeMs;

        if (storefront.Value is not null && storeBranchProducts is not null)
        {
            IReadOnlyDictionary<Guid, bool> stock = await LoadStockMapAsync(
                storefront.Value.StoreId,
                storeBranchProducts,
                cards.Select(item => item.Id),
                cancellationToken);
            HashSet<Guid> ambiguousProductIds = AmbiguousProductIds(storeBranchProducts);
            var stocked = new List<ProductCardResponse>(cards.Count);
            foreach (ProductCardResponse card in cards)
            {
                bool? available = !ambiguousProductIds.Contains(card.Id) && !stock.ContainsKey(card.Id)
                    ? null
                    : await StorefrontStock.ForSelectedOfferAsync(
                        inventoryApi, storefront.Value.StoreId, card, stock,
                        ambiguousProductIds, cancellationToken);
                stocked.Add(card with { InStock = available });
            }

            cards = stocked;
        }

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Catalog product page: Rows={Rows}, CountSource={CountSource}, CountMs={CountMs}, PageMs={PageMs}, ScopeMs={ScopeMs}, ComposeMs={ComposeMs}, PricingMs={PricingMs}, InventoryMs={InventoryMs}",
                rows.Count, candidateTotalCount.HasValue ? "Candidates" : "Sql",
                countElapsedMs, pageElapsedMs, scopeMs, composeMs, pricingMs,
                detailTimer.ElapsedMilliseconds - scopeMs - composeMs - pricingMs);
        }

        return ToPage(cards, page, pageSize, totalCount,
            storefront.Value is null ? ProductAccessRequestState.ActivationRequired : ProductAccessRequestState.Active);
    }

    private async Task<Result<PaginatedResult<GetProductsItemResponse>>> RankStorefrontPageAsync(
        DbConnection connection,
        Guid userId,
        CatalogStorefrontContext storefront,
        Guid customerId,
        Guid? vendorId,
        Guid? visitorVendorBranchId,
        IReadOnlySet<Guid>? visitorProductIds,
        DynamicParameters parameters,
        int? candidateTotalCount,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var countTimer = Stopwatch.StartNew();
        const string countSql = "SELECT COUNT(*) " + BaseSql + ";";
        int totalCount = candidateTotalCount ?? await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(countSql, parameters, cancellationToken: cancellationToken));
        long countElapsedMs = countTimer.ElapsedMilliseconds;
        if (totalCount == 0)
        {
            return EmptyPage(page, pageSize);
        }

        const string candidateSql =
            $"""
            SELECT
                {ProductColumns}
            {BaseSql}
            ORDER BY p.[Name] ASC, p.[Id] ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var pageTimer = Stopwatch.StartNew();
        List<GetProductsRow> candidates =
            (await connection.QueryAsync<GetProductsRow>(new CommandDefinition(candidateSql, parameters, cancellationToken: cancellationToken))).AsList();
        long pageElapsedMs = pageTimer.ElapsedMilliseconds;
        if (candidates.Count == 0)
        {
            return EmptyPage(page, pageSize, totalCount);
        }

        var detailTimer = Stopwatch.StartNew();
        StoreProductScope storeBranchProducts = await storefrontPricing.ResolveScopeAsync(
            storefront.StoreId, vendorId, visitorVendorBranchId,
            [.. candidates.Select(row => row.Id)], visitorProductIds, cancellationToken);
        long scopeMs = detailTimer.ElapsedMilliseconds;

        IReadOnlyDictionary<Guid, bool> map = await LoadStockMapAsync(
            storefront.StoreId,
            storeBranchProducts,
            candidates.Select(row => row.Id),
            cancellationToken);
        long stockMapMs = detailTimer.ElapsedMilliseconds - scopeMs;

        IReadOnlyList<ProductCardResponse> composed =
            await GetProductsComposer.ComposeAsync(connection, userId, candidates, storage);
        long composeMs = detailTimer.ElapsedMilliseconds - scopeMs - stockMapMs;
        composed = await storefrontPricing.ApplyAsync(
            composed,
            storefront,
            storeBranchProducts,
            customerId,
            storefront.StoreId,
            vendorId,
            quantities: null,
            cancellationToken);
        long pricingMs = detailTimer.ElapsedMilliseconds - scopeMs - stockMapMs - composeMs;

        HashSet<Guid> ambiguousProductIds = AmbiguousProductIds(storeBranchProducts);
        var cards = new List<ProductCardResponse>(composed.Count);
        foreach (ProductCardResponse card in composed)
        {
            bool? inStock = !ambiguousProductIds.Contains(card.Id) && !map.ContainsKey(card.Id)
                ? null
                : await StorefrontStock.ForSelectedOfferAsync(
                    inventoryApi, storefront.StoreId, card, map, ambiguousProductIds, cancellationToken);
            cards.Add(card with { InStock = inStock });
        }

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Catalog product page: Rows={Rows}, CountSource={CountSource}, CountMs={CountMs}, PageMs={PageMs}, ScopeMs={ScopeMs}, ComposeMs={ComposeMs}, PricingMs={PricingMs}, InventoryMs={InventoryMs}",
                candidates.Count, candidateTotalCount.HasValue ? "Candidates" : "Sql",
                countElapsedMs, pageElapsedMs, scopeMs, composeMs, pricingMs,
                detailTimer.ElapsedMilliseconds - scopeMs - composeMs - pricingMs + stockMapMs);
        }
        return ToPage(StorefrontPageOrder.Rank(cards), page, pageSize, totalCount,
            ProductAccessRequestState.Active);
    }

    private Task<IReadOnlyDictionary<Guid, bool>> LoadStockMapAsync(
        Guid storeId,
        StoreProductScope storeBranchProducts,
        IEnumerable<Guid> productIds,
        CancellationToken cancellationToken)
    {
        InventoryBranchProductScope[] scopes =
        [
            .. StoreBranchProductResolver.AvailabilityScopes(storeBranchProducts, productIds)
                .Select(scope => new InventoryBranchProductScope(scope.VendorBranchId, scope.ProductIds))
        ];

        return inventoryApi.GetPositiveStockMapAsync(storeId, scopes, cancellationToken);
    }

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
        ProductAccessRequestState accessRequestState) =>
        new(
            [.. cards.Select(card => GetProductsItemResponse.From(card, accessRequestState))],
            page,
            pageSize,
            totalCount);

    private static HashSet<Guid> AmbiguousProductIds(StoreProductScope scope) =>
        [.. scope.Offers.GroupBy(offer => offer.ProductId)
            .Where(group => group.Select(offer => offer.VendorBranchId).Distinct().Skip(1).Any())
            .Select(group => group.Key)];

    internal static PaginatedResult<GetProductsItemResponse> ToPreviewPage(
        IReadOnlyList<ProductCardResponse> cards,
        Guid vendorId,
        int page,
        int pageSize,
        int totalCount,
        VendorBranchAccessRequestStatus? latestRequestStatus) =>
        ToPage(
            [.. cards.Select(card => card with
            {
                ListedVendorId = vendorId,
                ListedPriceSource = StorefrontPriceSources.CatalogBasePrice
            })],
            page,
            pageSize,
            totalCount,
            latestRequestStatus == VendorBranchAccessRequestStatus.Pending
                ? ProductAccessRequestState.ActivationPending
                : ProductAccessRequestState.ActivationRequired);

    private static string ToJsonIds(IEnumerable<Guid>? ids) =>
        JsonSerializer.Serialize((ids ?? []).Where(id => id != Guid.Empty).Distinct());
}

internal static class CatalogCandidateIntersection
{
    internal static Guid[] Apply(IReadOnlyCollection<Guid> catalogCandidates,
        IEnumerable<Guid> branchEligibleProducts)
    {
        HashSet<Guid> candidateIds = [.. catalogCandidates];
        return [.. branchEligibleProducts.Where(candidateIds.Contains).Distinct()];
    }
}

