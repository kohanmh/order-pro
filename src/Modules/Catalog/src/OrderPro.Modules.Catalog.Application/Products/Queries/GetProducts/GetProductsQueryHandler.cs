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
using OrderPro.Modules.Catalog.Domain.Search;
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
            AND p.VendorID <> '00000000-0000-0000-0000-000000000000'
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
                @HasBrandIds = 0
                OR EXISTS (
                    SELECT 1
                    FROM [catalog].Brands AS b
                    WHERE b.Id = p.BrandId AND b.IsActive = 1
                        AND b.Id IN (
                            SELECT selected.Id FROM OPENJSON(@BrandIds) WITH (Id uniqueidentifier '$') AS selected
                        )
                )
            )
            AND (
                @HasVendorIds = 0
                OR p.VendorID IN (
                    SELECT selected.Id FROM OPENJSON(@VendorIds) WITH (Id uniqueidentifier '$') AS selected
                )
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
                @HasDiscountedSection = 0
                OR p.Id IN (SELECT CAST([value] AS uniqueidentifier) FROM OPENJSON(@DiscountedProductIds))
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
            AND p.VendorID <> '00000000-0000-0000-0000-000000000000'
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
        p.[UpdatedAtUtc] AS {nameof(GetProductsRow.UpdatedAtUtc)},
        p.[VendorID] AS {nameof(GetProductsRow.VendorId)}
        """;

    private const string ScopedLightSql =
        "SELECT p.[Id] AS " + nameof(StorefrontOrderRow.Id)
        + ", p.[Name] AS " + nameof(StorefrontOrderRow.Name)
        + ", p.[BasePrice] AS " + nameof(StorefrontOrderRow.BasePrice)
        + ", p.[MinOrderQuantity] AS " + nameof(StorefrontOrderRow.MinOrderQuantity)
        + ", p.[PackSize] AS " + nameof(StorefrontOrderRow.PackSize)
        + ", p.[MaxOrderQuantity] AS " + nameof(StorefrontOrderRow.MaxOrderQuantity)
        + " " + ScopedBaseSql + ";";

    private const string VerifiedLightSql =
        "SELECT p.[Id] AS " + nameof(StorefrontOrderRow.Id)
        + ", p.[Name] AS " + nameof(StorefrontOrderRow.Name)
        + ", p.[BasePrice] AS " + nameof(StorefrontOrderRow.BasePrice)
        + ", p.[MinOrderQuantity] AS " + nameof(StorefrontOrderRow.MinOrderQuantity)
        + ", p.[PackSize] AS " + nameof(StorefrontOrderRow.PackSize)
        + ", p.[MaxOrderQuantity] AS " + nameof(StorefrontOrderRow.MaxOrderQuantity)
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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        Guid[]? sectionProductIds = null;
        bool filterByTimedDiscount = false;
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

            bool isTimedOffersSection = string.Equals(
                section.DisplayType,
                HomepageDisplayType.TimedOffers.ToString(),
                StringComparison.OrdinalIgnoreCase);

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

            // Explicit products define membership. Timed discounts filter auto-populated sections.
            filterByTimedDiscount = isTimedOffersSection && sectionProductIds.Length == 0;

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

        Guid[] selectedBrandIds = [.. (request.BrandIds ?? []).Where(id => id != Guid.Empty).Distinct()];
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
        bool hasBrand = selectedBrandIds.Length > 0;
        parameters.Add("HasBrandIds", hasBrand ? 1 : 0);
        parameters.Add("BrandIds", ToJsonIds(selectedBrandIds));
        parameters.Add("HasVendorIds", selectedVendorIds.Length > 0 ? 1 : 0);
        parameters.Add("VendorIds", ToJsonIds(selectedVendorIds));
        parameters.Add("StoreBranchProductIds", ToJsonIds(null));
        parameters.Add("HasVisitorProducts", request.VisitorProductIds is null ? 0 : 1);
        parameters.Add("VisitorProductIds", ToJsonIds(request.VisitorProductIds));
        parameters.Add("HasSection", sectionProductIds is null ? 0 : 1);
        parameters.Add("SectionProductIds", ToJsonIds(sectionProductIds));
        parameters.Add("HasDiscountedSection", 0);
        parameters.Add("DiscountedProductIds", ToJsonIds(null));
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
        if (storefront.Value is not null)
        {
            var eligibilityTimer = Stopwatch.StartNew();
            Guid[]? candidateProductIds = null;
            long candidateElapsedMs = 0;
            if (includeCatalogPreview || categoryIds is not null || hasSearch || hasBrand
                || selectedVendorIds.Length > 0 || request.VisitorProductIds is not null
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

            eligibleProductIds = includeCatalogPreview && candidateProductIds is not null
                ? candidateProductIds
                : await storefrontPricing.EligibleProductIdsAsync(
                    storefront.Value.StoreId,
                    vendorId,
                    request.VisitorVendorBranchId,
                    candidateProductIds,
                    request.VisitorProductIds,
                    cancellationToken);
            if (candidateProductIds is not null && !includeCatalogPreview)
            {
                eligibleProductIds = CatalogCandidateIntersection.Apply(candidateProductIds, eligibleProductIds);
            }

            if (filterByTimedDiscount)
            {
                eligibleProductIds = await DiscountedProductIdsAsync(
                    connection,
                    request,
                    storefront.Value,
                    vendorId,
                    eligibleProductIds,
                    cancellationToken);
                parameters.Add("HasDiscountedSection", 1);
                parameters.Add("DiscountedProductIds", ToJsonIds(eligibleProductIds));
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

            parameters.Add("StoreBranchProductIds", ToJsonIds(eligibleProductIds));
        }

        if (filterByTimedDiscount && eligibleProductIds is null)
        {
            Guid[] sectionCandidates = (await connection.QueryAsync<Guid>(new CommandDefinition(
                "SELECT p.Id " + BaseSql + ";",
                parameters,
                cancellationToken: cancellationToken))).ToArray();
            Guid[] discountedProductIds = await DiscountedProductIdsAsync(
                connection,
                request,
                storefront.Value,
                vendorId,
                sectionCandidates,
                cancellationToken);
            parameters.Add("HasDiscountedSection", 1);
            parameters.Add("DiscountedProductIds", ToJsonIds(discountedProductIds));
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
                connection,
                request,
                storefront.Value!,
                vendorId,
                eligibleProductIds,
                parameters,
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
        StoreProductScope? storeBranchProducts = storefront.Value is null || rows.Count == 0
            ? null
            : await storefrontPricing.ResolveScopeAsync(
                storefront.Value.StoreId, vendorId, request.VisitorVendorBranchId,
                [.. rows.Select(row => row.Id)], request.VisitorProductIds, cancellationToken);
        long scopeMs = detailTimer.ElapsedMilliseconds;
        IReadOnlyList<ProductCardResponse> cards =
            await GetProductsComposer.ComposeAsync(connection, request.UserId, rows, storage, cancellationToken);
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
            cards = await StorefrontStock.ApplyAsync(inventoryApi, storefront.Value.StoreId, cards, cancellationToken);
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
        Guid? vendorId,
        Guid[] eligibleProductIds,
        DynamicParameters parameters,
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
            storefront.StoreId, vendorId, request.VisitorVendorBranchId,
            eligibleProductIds, request.VisitorProductIds, cancellationToken);
        scope = scope.RestrictToVendors(selectedVendorIds.ToHashSet());
        long scopeMs = orderTimer.ElapsedMilliseconds - lightMs;
        IReadOnlyList<ProductCardResponse> rankedStock = await StorefrontStock.ForRankingAsync(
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
        var stockGroups = rankedStock.ToDictionary(card => card.Id, card => card.InStock == true
            ? StorefrontOrdering.InStockGroup
            : StorefrontOrdering.OutOfStockGroup);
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
        StoreProductScope pageScope = ScopeForPage(scope, pageIdSet);
        IReadOnlyList<ProductCardResponse> cards =
            await GetProductsComposer.ComposeAsync(connection, request.UserId, rows, storage, cancellationToken);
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

        List<ProductCardResponse> stocked = [.. await StorefrontStock.ApplyAsync(
            inventoryApi, storefront.StoreId, cards, cancellationToken)];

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
            customerApi, pricingApi, storefront, previewOwners.Values, cancellationToken);
        return new PaginatedResult<GetProductsItemResponse>(
            [.. stocked.Select(card => GetProductsItemResponse.From(
                card,
                previewOwners.TryGetValue(card.Id, out Guid owner) ? previewStates[owner] : ProductAccessRequestState.Active,
                CatalogStockAlert.Resolve(card, pendingAlertVendorProductIds)))],
            page, pageSize, totalCount);
    }

    private async Task<Guid[]> DiscountedProductIdsAsync(
        DbConnection connection,
        GetProductsQuery request,
        CatalogStorefrontContext? storefront,
        Guid? vendorId,
        IReadOnlyCollection<Guid> candidateProductIds,
        CancellationToken cancellationToken)
    {
        var discountedProductIds = new List<Guid>();
        foreach (Guid[] productBatch in candidateProductIds.Chunk(100))
        {
            IReadOnlyList<GetProductsRow> rows = await GetProductsComposer.LoadActiveByIdsAsync(
                connection,
                productBatch,
                cancellationToken);
            IReadOnlyList<ProductCardResponse> cards = await GetProductsComposer.ComposeAsync(
                connection,
                request.UserId,
                rows,
                storage,
                cancellationToken);
            StoreProductScope scope = request.StoreId == Guid.Empty
                ? StoreProductScope.Empty
                : await storefrontPricing.ResolveScopeAsync(
                    request.StoreId,
                    vendorId,
                    request.VisitorVendorBranchId,
                    productBatch,
                    request.VisitorProductIds,
                    cancellationToken);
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

        return [.. discountedProductIds.Distinct()];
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

