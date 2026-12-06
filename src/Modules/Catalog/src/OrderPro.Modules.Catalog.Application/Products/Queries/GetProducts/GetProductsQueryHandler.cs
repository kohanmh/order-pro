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
using OrderPro.Modules.Catalog.Domain.HomepageSections;
using OrderPro.Modules.Catalog.Domain.HomepageSections.HomepageAudienceRestrictions;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.ProductStockAlerts;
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
    IProductStockAlertRepository productStockAlerts,
    IStorageProvider storage,
    ILogger<GetProductsQueryHandler> logger)
    : IQueryHandler<GetProductsQuery, PaginatedResult<GetProductsItemResponse>>
{
    private const string BaseSqlWithoutCategory =
        $"""
        FROM [catalog].Products AS p
        WHERE p.IsActive = 1
            AND {CatalogStorefrontScope.HasActiveCategorySql}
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
                @HasBrand = 0
                OR EXISTS (
                    SELECT 1
                    FROM [catalog].Brands AS b
                    WHERE b.Id = p.BrandId AND b.IsActive = 1
                        AND b.Slug IN (SELECT [value] FROM OPENJSON(@BrandSlugs))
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
                @HasVisitorProducts = 0
                OR p.Id IN (SELECT CAST([value] AS uniqueidentifier) FROM OPENJSON(@VisitorProductIds))
            )
            AND (
                @HasSection = 0
                OR p.Id IN (SELECT CAST([value] AS uniqueidentifier) FROM OPENJSON(@SectionProductIds))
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

    private const string CategoryFilterSql =
        """
            AND (
                @HasCategory = 0
                OR EXISTS (
                    SELECT 1
                    FROM [catalog].ProductCategories AS pc
                    WHERE pc.ProductId = p.Id
                        AND pc.CategoryId IN (SELECT CAST([value] AS uniqueidentifier) FROM OPENJSON(@CategoryIds))
                )
            )
        """;

    private const string BaseSql = BaseSqlWithoutCategory + CategoryFilterSql;

    private const string VerifiedIdsBaseSql =
        """
        FROM [catalog].Products AS p
        WHERE p.IsActive = 1
            AND p.Id IN (
                SELECT allowed.Id
                FROM OPENJSON(@StoreBranchProductIds)
                    WITH (Id uniqueidentifier '$') AS allowed
            )
        """;

    private const string StoreBranchProductsSql =
        """
            AND p.Id IN (
                SELECT allowed.Id
                FROM OPENJSON(@StoreBranchProductIds)
                    WITH (Id uniqueidentifier '$') AS allowed
            )
        """;

    private const string ScopedBaseSql = BaseSql + StoreBranchProductsSql;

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

    private const string ScopedLightSql =
        "SELECT p.[Id] AS " + nameof(StorefrontOrderRow.Id)
        + ", p.[Name] AS " + nameof(StorefrontOrderRow.Name)
        + ", p.[BasePrice] AS " + nameof(StorefrontOrderRow.BasePrice)
        + ", p.[MinOrderQuantity] AS " + nameof(StorefrontOrderRow.MinOrderQuantity)
        + ", p.[PackSize] AS " + nameof(StorefrontOrderRow.PackSize)
        + " " + ScopedBaseSql + ";";

    private const string VerifiedLightSql =
        "SELECT p.[Id] AS " + nameof(StorefrontOrderRow.Id)
        + ", p.[Name] AS " + nameof(StorefrontOrderRow.Name)
        + ", p.[BasePrice] AS " + nameof(StorefrontOrderRow.BasePrice)
        + ", p.[MinOrderQuantity] AS " + nameof(StorefrontOrderRow.MinOrderQuantity)
        + ", p.[PackSize] AS " + nameof(StorefrontOrderRow.PackSize)
        + " " + VerifiedIdsBaseSql + ";";

    private const string ScopedDataSql =
        "SELECT " + ProductColumns + " " + ScopedBaseSql
        + " ORDER BY p.[Name] ASC, p.[Id] ASC"
        + " OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;";

    private const string VerifiedDataSql =
        "SELECT " + ProductColumns + " " + VerifiedIdsBaseSql
        + " ORDER BY p.[Name] ASC, p.[Id] ASC"
        + " OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;";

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
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        Guid[]? sectionProductIds = null;
        if (request.SectionId is Guid sectionId)
        {
            const string sectionSql =
                """
                SELECT Id, Title, DisplayType, CategoryId, SortOrder, MaxProducts, StartsAtUtc, EndsAtUtc
                FROM [catalog].HomepageSections
                WHERE Id = @SectionId
                    AND IsActive = 1
                    AND (StartsAtUtc IS NULL OR StartsAtUtc <= @Now)
                    AND (EndsAtUtc IS NULL OR EndsAtUtc >= @Now);
                SELECT SectionId, Kind, AudienceId
                FROM [catalog].HomepageAudienceRestrictions
                WHERE SectionId = @SectionId;
                """;
            using SqlMapper.GridReader sectionReader = await connection.QueryMultipleAsync(
                new CommandDefinition(sectionSql, new { SectionId = sectionId, Now = DateTime.UtcNow }, cancellationToken: cancellationToken));
            SectionRow? section = await sectionReader.ReadFirstOrDefaultAsync<SectionRow>();
            if (section is null)
            {
                return EmptyPage(page, pageSize);
            }

            RestrictionRow[] sectionRestrictions = (await sectionReader.ReadAsync<RestrictionRow>()).ToArray();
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

            const string sectionProductsSql =
                """
                SELECT ProductId
                FROM [catalog].HomepageSectionProducts
                WHERE SectionId = @SectionId
                ORDER BY SortOrder ASC, ProductId ASC;
                """;
            sectionProductIds = (await connection.QueryAsync<Guid>(new CommandDefinition(
                sectionProductsSql, new { SectionId = sectionId }, cancellationToken: cancellationToken))).ToArray();

            if (sectionProductIds.Length == 0 && section.CategoryId is Guid categoryId)
            {
                const string categorySql = "SELECT Id, ParentId, Slug, IsActive FROM [catalog].Categories";
                List<CategoryTreeRow> sectionTree = (await connection.QueryAsync<CategoryTreeRow>(
                    new CommandDefinition(categorySql, cancellationToken: cancellationToken))).AsList();
                CategoryTreeRow? category = sectionTree.FirstOrDefault(row => row.Id == categoryId && row.IsActive);
                if (category is null)
                {
                    return EmptyPage(page, pageSize);
                }

                HashSet<Guid> descendants = CatalogProductComposer.Descendants(
                    [.. sectionTree.Where(row => row.IsActive)], category.Slug);
                if (descendants.Count > 0)
                {
                    const string sectionCategoryProductsSql =
                        "SELECT DISTINCT ProductId FROM [catalog].ProductCategories WHERE CategoryId IN @Ids";
                    sectionProductIds = (await connection.QueryAsync<Guid>(new CommandDefinition(
                        sectionCategoryProductsSql,
                        new { Ids = descendants.ToArray() },
                        cancellationToken: cancellationToken))).ToArray();
                }
            }

            sectionProductIds ??= [];
            if (sectionProductIds.Length == 0)
            {
                return EmptyPage(page, pageSize);
            }
        }
        Task<IReadOnlyList<Guid>>? vendorProductsTask = vendorId is Guid assignedVendor && !previewUnassignedVendor
            ? pricingApi.GetActiveProductIdsForVendorAsync(assignedVendor, cancellationToken)
            : null;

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

        // `brand` stays a single query parameter for existing callers and is
        // extended to a comma-separated slug list for multi-brand filters.
        string[] brandSlugs =
        [
            .. (request.BrandSlug ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(slug => slug.ToLowerInvariant())
                .Distinct()
        ];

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
        parameters.Add("HasBrand", brandSlugs.Length > 0 ? 1 : 0);
        parameters.Add("BrandSlugs", JsonSerializer.Serialize(brandSlugs));
        parameters.Add("HasVendor", vendorId is not null ? 1 : 0);
        parameters.Add("PreviewVendorId", previewVendorId, dbType: System.Data.DbType.Guid);
        parameters.Add("VendorProductIds", ToJsonIds(vendorProductIds));
        parameters.Add("StoreBranchProductIds", ToJsonIds(null));
        parameters.Add("HasVisitorProducts", request.VisitorProductIds is null ? 0 : 1);
        parameters.Add("VisitorProductIds", ToJsonIds(request.VisitorProductIds));
        parameters.Add("HasSection", sectionProductIds is null ? 0 : 1);
        parameters.Add("SectionProductIds", ToJsonIds(sectionProductIds));
        parameters.Add("SortByPrice", sortByPrice ? 1 : 0);
        parameters.Add("SortPriceDescending", sortPriceDescending ? 1 : 0);
        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);
        parameters.Add("ApplyAudience", storefront.Value is null ? 0 : 1);
        parameters.Add("CustomerCategoryIds", ToJsonIds(storefront.Value?.CustomerCategoryIds));
        parameters.Add("StoreCategoryIds", ToJsonIds(storefront.Value?.StoreCategoryIds));

        int? candidateTotalCount = null;
        Guid[]? eligibleProductIds = null;
        bool verifiedCatalogFilterIds = false;
        if (storefront.Value is not null && !previewUnassignedVendor)
        {
            var eligibilityTimer = Stopwatch.StartNew();
            Guid[]? candidateProductIds = null;
            long candidateElapsedMs = 0;
            if (categoryIds is not null || hasSearch || brandSlugs.Length > 0
                || vendorId is not null || request.VisitorProductIds is not null
                || request.SectionId is not null)
            {
                string candidateSql = categoryIds is not null
                    ? "SELECT p.Id " + BaseSqlWithoutCategory + " AND p.Id IN (SELECT pc.ProductId FROM [catalog].ProductCategories AS pc INNER JOIN OPENJSON(@CategoryIds) WITH (Id uniqueidentifier '$') AS allowed ON allowed.Id = pc.CategoryId);"
                    : "SELECT p.Id " + BaseSql + ";";
                candidateProductIds = (await connection.QueryAsync<Guid>(new CommandDefinition(
                    candidateSql, parameters, cancellationToken: cancellationToken))).ToArray();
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

            eligibleProductIds = await storefrontPricing.EligibleProductIdsAsync(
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

            parameters.Add("StoreBranchProductIds", ToJsonIds(eligibleProductIds));
        }

        if (eligibleProductIds is not null)
        {
            // The storefront list is ordered globally (stock group, then the
            // selected sort, then ProductId) over the whole eligible set
            // before paging, for every sort including price.
            return await OrderedStorefrontPageAsync(
                connection,
                request,
                storefront.Value!,
                eligibleProductIds,
                parameters,
                sortByPrice,
                sortPriceDescending,
                page,
                pageSize,
                verifiedCatalogFilterIds,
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
            await GetProductsComposer.ComposeAsync(connection, request.UserId, rows, storage, cancellationToken);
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
        DbConnection connection,
        GetProductsQuery request,
        CatalogStorefrontContext storefront,
        Guid[] eligibleProductIds,
        DynamicParameters parameters,
        bool sortByPrice,
        bool sortPriceDescending,
        int page,
        int pageSize,
        bool verifiedCatalogFilterIds,
        CancellationToken cancellationToken)
    {
        var orderTimer = Stopwatch.StartNew();
        // Once candidateSql has applied the complete Catalog filter set, the
        // server-owned intersection is the filter for both reads. This avoids
        // evaluating ProductCategories again in lightSql and dataSql.
        string lightSql = verifiedCatalogFilterIds ? VerifiedLightSql : ScopedLightSql;
        List<StorefrontOrderRow> orderRows = (await connection.QueryAsync<StorefrontOrderRow>(
            new CommandDefinition(lightSql, parameters, cancellationToken: cancellationToken))).AsList();
        long lightMs = orderTimer.ElapsedMilliseconds;
        int totalCount = orderRows.Count;
        if (totalCount == 0)
        {
            return EmptyPage(page, pageSize);
        }

        StoreProductScope scope = await storefrontPricing.ResolveScopeAsync(
            storefront.StoreId, request.VendorId, request.VisitorVendorBranchId,
            eligibleProductIds, request.VisitorProductIds, cancellationToken);
        long scopeMs = orderTimer.ElapsedMilliseconds - lightMs;
        IReadOnlyDictionary<Guid, int> stockGroups = await ResolveStockGroupsAsync(
            scope, orderRows, request, storefront, cancellationToken);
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
        parameters.Add("StoreBranchProductIds", ToJsonIds(pageIds));
        parameters.Add("Offset", 0);
        string dataSql = verifiedCatalogFilterIds ? VerifiedDataSql : ScopedDataSql;
        var detailTimer = Stopwatch.StartNew();
        List<GetProductsRow> rows = (await connection.QueryAsync<GetProductsRow>(
            new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).AsList();
        long pageReadMs = detailTimer.ElapsedMilliseconds;
        long orderMs = orderTimer.ElapsedMilliseconds;
        StoreProductScope pageScope = ScopeForPage(scope, pageIds, pageIdSet);
        IReadOnlyList<ProductCardResponse> cards =
            await GetProductsComposer.ComposeAsync(connection, request.UserId, rows, storage, cancellationToken);
        long composeMs = detailTimer.ElapsedMilliseconds - pageReadMs;
        cards = await storefrontPricing.ApplyAsync(
            cards,
            storefront,
            pageScope,
            request.CustomerId,
            request.StoreId,
            request.VendorId,
            quantities: null,
            cancellationToken);
        long pricingMs = detailTimer.ElapsedMilliseconds - pageReadMs - composeMs;

        IReadOnlyDictionary<Guid, bool> stock = await LoadStockMapAsync(
            storefront.StoreId,
            pageScope,
            cards.Select(card => card.Id),
            cancellationToken);
        HashSet<Guid> ambiguousProductIds = AmbiguousProductIds(pageScope);
        var stocked = new List<ProductCardResponse>(cards.Count);
        foreach (ProductCardResponse card in cards)
        {
            bool? available = !ambiguousProductIds.Contains(card.Id) && !stock.ContainsKey(card.Id)
                ? null
                : await StorefrontStock.ForSelectedOfferAsync(
                    inventoryApi, storefront.StoreId, card, stock,
                    ambiguousProductIds, cancellationToken);
            stocked.Add(card with { InStock = available });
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
                "Catalog product ordering: Eligible={Eligible}, InStock={InStock}, UnknownStock={UnknownStock}, OutOfStock={OutOfStock}, OrderMs={OrderMs}, LightSqlMs={LightSqlMs}, ScopeMs={ScopeMs}, StockMs={StockMs}, SortMs={SortMs}, PageSqlMs={PageSqlMs}, PageRows={PageRows}, ComposeMs={ComposeMs}, PricingMs={PricingMs}",
                totalCount,
                stockGroups.Values.Count(group => group == StorefrontOrdering.InStockGroup),
                stockGroups.Values.Count(group => group == StorefrontOrdering.UnknownStockGroup),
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

        return ToPage(stocked, page, pageSize, totalCount,
            pendingAlertVendorProductIds, ProductAccessRequestState.Active);
    }

    /// <summary>
    /// Stock group per product with the same criterion the card uses: the
    /// grouped availability of the offering branch inside the store scope.
    /// Products offered by several branches follow the listed (priced) branch,
    /// exactly like <see cref="StorefrontStock.ForSelectedOfferAsync"/>.
    /// Availability is read once per branch scope — never per product.
    /// </summary>
    private async Task<IReadOnlyDictionary<Guid, int>> ResolveStockGroupsAsync(
        StoreProductScope scope,
        List<StorefrontOrderRow> orderRows,
        GetProductsQuery request,
        CatalogStorefrontContext storefront,
        CancellationToken cancellationToken)
    {
        Guid[] productIds = [.. orderRows.Select(row => row.Id)];
        var branchStock = new Dictionary<Guid, IReadOnlyDictionary<Guid, bool>>();
        foreach (InventoryBranchProductScope branchScope in
            StoreBranchProductResolver.AvailabilityScopes(scope, productIds))
        {
            branchStock[branchScope.VendorBranchId] = await inventoryApi.GetPositiveStockMapAsync(
                storefront.StoreId, [branchScope], cancellationToken);
        }

        var offersByProduct = scope.Offers
            .GroupBy(offer => offer.ProductId)
            .ToDictionary(group => group.Key, group => group.ToArray());
        Guid[] ambiguousIds =
        [
            .. offersByProduct
                .Where(pair => pair.Value.Select(offer => offer.VendorBranchId).Distinct().Skip(1).Any())
                .Select(pair => pair.Key)
        ];
        IReadOnlyDictionary<Guid, Guid> listedBranches = ambiguousIds.Length == 0
            ? new Dictionary<Guid, Guid>()
            : await ResolveListedBranchesAsync(
                ambiguousIds, scope, orderRows, request, cancellationToken);

        var groups = new Dictionary<Guid, int>(orderRows.Count);
        foreach (StorefrontOrderRow row in orderRows)
        {
            if (!offersByProduct.TryGetValue(row.Id, out StoreProductOffer[]? offers)
                || offers.Length == 0)
            {
                groups[row.Id] = StorefrontOrdering.UnknownStockGroup;
                continue;
            }

            Guid[] branches = [.. offers.Select(offer => offer.VendorBranchId).Distinct()];
            bool ambiguous = branches.Length > 1;
            Guid branchId = ambiguous
                ? listedBranches.GetValueOrDefault(row.Id, branches[0])
                : branches[0];
            bool available = false;
            bool tracked = branchStock.TryGetValue(branchId, out IReadOnlyDictionary<Guid, bool>? map)
                && map.TryGetValue(row.Id, out available);
            if (tracked)
            {
                groups[row.Id] = available
                    ? StorefrontOrdering.InStockGroup
                    : StorefrontOrdering.OutOfStockGroup;
            }
            else
            {
                // Multi-branch cards always resolve to a definitive state via
                // the selected offer; single-branch gaps stay unknown.
                groups[row.Id] = ambiguous
                    ? StorefrontOrdering.OutOfStockGroup
                    : StorefrontOrdering.UnknownStockGroup;
            }
        }

        return groups;
    }

    /// <summary>
    /// Listed branch for multi-branch products, mirroring the card pricing:
    /// the bulk vendor list price over the allowed branches, with the
    /// deterministic offer pick as fallback when no price row exists.
    /// </summary>
    private async Task<IReadOnlyDictionary<Guid, Guid>> ResolveListedBranchesAsync(
        Guid[] ambiguousIds,
        StoreProductScope scope,
        List<StorefrontOrderRow> orderRows,
        GetProductsQuery request,
        CancellationToken cancellationToken)
    {
        var rowsById = orderRows.ToDictionary(row => row.Id);
        Guid[] branchIds = [.. scope.Branches.Select(branch => branch.VendorBranchId).Distinct()];
        PricingVendorListPriceItem[] items =
        [
            .. ambiguousIds
                .Where(rowsById.ContainsKey)
                .Select(id => new PricingVendorListPriceItem(
                    id,
                    Math.Max(1, Product.FirstPackMultiple(
                        rowsById[id].MinOrderQuantity,
                        rowsById[id].PackSize))))
        ];
        var prices = new List<PricingVendorListPrice>();
        foreach (PricingVendorListPriceItem[] batch in items.Chunk(100))
        {
            prices.AddRange(await pricingApi.GetVendorListPricesAsync(
                batch,
                vendorId: null,
                request.CustomerId,
                request.StoreId,
                branchIds,
                cancellationToken));
        }

        var listed = prices
            .Where(price => price.VendorBranchId != Guid.Empty)
            .GroupBy(price => price.ProductId)
            .ToDictionary(group => group.Key, group => group.First().VendorBranchId);
        foreach (Guid productId in ambiguousIds)
        {
            if (listed.ContainsKey(productId) || !rowsById.TryGetValue(productId, out StorefrontOrderRow? row))
            {
                continue;
            }

            StoreProductOffer? fallback = scope.Offers
                .Where(offer => offer.ProductId == productId)
                .OrderBy(offer => offer.MinimumQuantity ?? row.MinOrderQuantity)
                .ThenBy(offer => offer.VendorBranchId)
                .ThenBy(offer => offer.VendorProductId)
                .FirstOrDefault();
            if (fallback is not null)
            {
                listed[productId] = fallback.VendorBranchId;
            }
        }
        return listed;
    }

    private static StoreProductScope ScopeForPage(
        StoreProductScope scope,
        Guid[] pageIds,
        HashSet<Guid> pageIdSet) =>
        new(
            pageIds,
            [
                .. scope.Branches
                    .Select(branch => new StoreBranchProducts(
                        branch.VendorBranchId,
                        [.. branch.ProductIds.Where(pageIdSet.Contains)]))
                    .Where(branch => branch.ProductIds.Count > 0)
            ],
            [.. scope.Offers.Where(offer => pageIdSet.Contains(offer.ProductId))]);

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
        IReadOnlySet<Guid> pendingAlertVendorProductIds,
        ProductAccessRequestState accessRequestState) =>
        new(
            [.. cards.Select(card => GetProductsItemResponse.From(
                card,
                accessRequestState,
                ResolveStockAlertState(card, pendingAlertVendorProductIds)))],
            page,
            pageSize,
            totalCount);

    private static ProductStockAlertState? ResolveStockAlertState(
        ProductCardResponse card,
        IReadOnlySet<Guid> pendingAlertVendorProductIds)
    {
        if (card.InStock != false || card.ListedVendorProductId is not Guid vendorProductId)
        {
            return null;
        }

        return pendingAlertVendorProductIds.Contains(vendorProductId)
            ? ProductStockAlertState.RequestRegistered
            : ProductStockAlertState.NotifyWhenAvailable;
    }

    private async Task<IReadOnlySet<Guid>> LoadPendingAlertVendorProductIdsAsync(
        GetProductsQuery request,
        IReadOnlyList<ProductCardResponse> cards,
        CancellationToken cancellationToken)
    {
        Guid[] vendorProductIds =
        [
            .. cards
                .Where(card => card.InStock == false && card.ListedVendorProductId is not null)
                .Select(card => card.ListedVendorProductId!.Value)
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];

        return await productStockAlerts.GetPendingVendorProductIdsAsync(
            request.UserId,
            request.CustomerId,
            request.StoreId,
            vendorProductIds,
            cancellationToken);
    }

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
            new HashSet<Guid>(),
            latestRequestStatus == VendorBranchAccessRequestStatus.Pending
                ? ProductAccessRequestState.ActivationPending
                : ProductAccessRequestState.ActivationRequired);

    private static string ToJsonIds(IEnumerable<Guid>? ids) =>
        JsonSerializer.Serialize((ids ?? []).Where(id => id != Guid.Empty).Distinct());

    private sealed record SectionRow(
        Guid Id,
        string Title,
        string DisplayType,
        Guid? CategoryId,
        int SortOrder,
        int MaxProducts,
        DateTime? StartsAtUtc,
        DateTime? EndsAtUtc);

    private sealed record RestrictionRow(Guid SectionId, string Kind, Guid AudienceId);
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

