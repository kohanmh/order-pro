using System.Data.Common;
using System.Text.Json;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;

internal sealed class GetProductsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IIdentityApi identityApi,
    ICustomerApi customerApi,
    IPricingApi pricingApi,
    IEngagementApi engagementApi,
    IInventoryApi inventoryApi,
    IStorageProvider storage)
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
                @HasVendor = 0
                OR p.Id IN (SELECT CAST([value] AS uniqueidentifier) FROM OPENJSON(@VendorProductIds))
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
        Task<IReadOnlyList<Guid>>? vendorProductsTask = vendorId is null
            ? null
            : pricingApi.GetActiveProductIdsForVendorAsync(vendorId.Value, cancellationToken);

        Result<CatalogStorefrontContext?> storefront = await storefrontTask;
        if (storefront.IsFailure)
        {
            return Result.Failure<PaginatedResult<GetProductsItemResponse>>(storefront.Error);
        }

        if (request.StoreId != Guid.Empty && storefront.Value is null)
        {
            return EmptyPage(page, pageSize);
        }

        Task<StoreProductScope>? storeBranchProductsTask = storefront.Value is null
            ? null
            : StoreBranchProductResolver.ResolveAsync(
                customerApi,
                pricingApi,
                storefront.Value.StoreId,
                vendorId,
                cancellationToken);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        Guid[]? categoryIds = null;
        string? categoryKey = string.IsNullOrWhiteSpace(request.CategorySlug)
            ? null
            : request.CategorySlug.Trim();
        if (categoryKey is not null)
        {
            const string treeSql = "SELECT Id, ParentId, Slug FROM [catalog].Categories WHERE IsActive = 1";
            List<CategoryTreeRow> tree = (await connection.QueryAsync<CategoryTreeRow>(treeSql)).AsList();
            HashSet<Guid> descendants = CatalogProductComposer.Descendants(tree, categoryKey);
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
            cancellationToken);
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

        Guid[] storeBranchProductIds = [Guid.Empty];
        StoreProductScope? storeBranchProducts = null;
        bool hasStoreBranchProducts = false;
        if (storeBranchProductsTask is not null)
        {
            storeBranchProducts = await storeBranchProductsTask;
            storeBranchProductIds = storeBranchProducts.ProductIds;
            if (storeBranchProductIds.Length == 0)
            {
                return EmptyPage(page, pageSize);
            }

            hasStoreBranchProducts = true;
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
        parameters.Add("VendorProductIds", ToJsonIds(vendorProductIds));
        parameters.Add("HasStoreBranchProducts", hasStoreBranchProducts ? 1 : 0);
        parameters.Add("StoreBranchProductIds", ToJsonIds(storeBranchProductIds));
        parameters.Add("HasVisitorProducts", request.VisitorProductIds is null ? 0 : 1);
        parameters.Add("VisitorProductIds", ToJsonIds(request.VisitorProductIds));
        parameters.Add("SortByPrice", sortByPrice ? 1 : 0);
        parameters.Add("SortPriceDescending", sortPriceDescending ? 1 : 0);
        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);
        parameters.Add("ApplyAudience", storefront.Value is null ? 0 : 1);
        parameters.Add("CustomerCategoryIds", ToJsonIds(storefront.Value?.CustomerCategoryIds));
        parameters.Add("StoreCategoryIds", ToJsonIds(storefront.Value?.StoreCategoryIds));

        bool rankByStock = !sortByPrice && storefront.Value is not null;
        if (rankByStock)
        {
            return await RankStorefrontPageAsync(
                connection,
                request.UserId,
                storefront.Value!,
                request.CustomerId,
                request.VendorId,
                storeBranchProducts!,
                parameters,
                page,
                pageSize,
                cancellationToken);
        }

        const string countSql = "SELECT COUNT(*) " + BaseSql + ";";
        int totalCount = await connection.ExecuteScalarAsync<int>(countSql, parameters);

        string dataSql =
            $"""
            SELECT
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
            {BaseSql}
            ORDER BY
                CASE WHEN @SortByPrice = 1 AND @SortPriceDescending = 1 THEN p.BasePrice END DESC,
                CASE WHEN @SortByPrice = 1 AND @SortPriceDescending = 0 THEN p.BasePrice END ASC,
                p.Name ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<GetProductsRow> rows = (await connection.QueryAsync<GetProductsRow>(dataSql, parameters)).AsList();
        IReadOnlyList<ProductCardResponse> cards =
            await GetProductsComposer.ComposeAsync(connection, request.UserId, rows, storage);
        cards = await ProductCardVendorPrices.ApplyAsync(
            pricingApi,
            cards,
            request.VendorId,
            request.CustomerId,
            request.StoreId,
            cancellationToken);
        cards = await ProductCardDiscounts.ApplyAsync(
            engagementApi,
            cards,
            storefront.Value,
            request.CustomerId,
            request.VendorId,
            cancellationToken);

        if (storefront.Value is not null && storeBranchProducts is not null)
        {
            IReadOnlyDictionary<Guid, bool> stock = await LoadStockMapAsync(
                storefront.Value.StoreId,
                storeBranchProducts,
                cards.Select(item => item.Id),
                cancellationToken);
            cards =
            [
                .. cards.Select(item => item with
                {
                    InStock = stock.TryGetValue(item.Id, out bool available) ? available : null
                })
            ];
        }

        return ToPage(cards, page, pageSize, totalCount);
    }

    private async Task<Result<PaginatedResult<GetProductsItemResponse>>> RankStorefrontPageAsync(
        DbConnection connection,
        Guid userId,
        CatalogStorefrontContext storefront,
        Guid customerId,
        Guid? vendorId,
        StoreProductScope storeBranchProducts,
        DynamicParameters parameters,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        const string countSql = "SELECT COUNT(*) " + BaseSql + ";";
        int totalCount = await connection.ExecuteScalarAsync<int>(countSql, parameters);
        if (totalCount == 0)
        {
            return EmptyPage(page, pageSize);
        }

        const string candidateSql =
            $"""
            SELECT
                p.[Id] AS {nameof(ProductStockRankRow.Id)},
                p.[Name] AS {nameof(ProductStockRankRow.Name)}
            {BaseSql}
            ORDER BY p.[Name] ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<ProductStockRankRow> candidates =
            (await connection.QueryAsync<ProductStockRankRow>(candidateSql, parameters)).AsList();
        if (candidates.Count == 0)
        {
            return EmptyPage(page, pageSize, totalCount);
        }

        IReadOnlyDictionary<Guid, bool> map = await LoadStockMapAsync(
            storefront.StoreId,
            storeBranchProducts,
            candidates.Select(row => row.Id),
            cancellationToken);

        Guid[] pageIds =
        [
            .. candidates
                .Select(row =>
                {
                    bool available = map.TryGetValue(row.Id, out bool inStock) && inStock;
                    return (row.Id, row.Name, available);
                })
                .OrderByDescending(x => x.available)
                .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                .Select(x => x.Id)
        ];

        IReadOnlyList<GetProductsRow> loaded =
            await GetProductsComposer.LoadActiveByIdsAsync(connection, pageIds);
        var byId = loaded.ToDictionary(row => row.Id);
        List<GetProductsRow> orderedRows = [];
        foreach (Guid id in pageIds)
        {
            if (byId.TryGetValue(id, out GetProductsRow? row))
            {
                orderedRows.Add(row);
            }
        }

        IReadOnlyList<ProductCardResponse> composed =
            await GetProductsComposer.ComposeAsync(connection, userId, orderedRows, storage);
        composed = await ProductCardVendorPrices.ApplyAsync(
            pricingApi,
            composed,
            vendorId,
            customerId,
            storefront.StoreId,
            cancellationToken);
        composed = await ProductCardDiscounts.ApplyAsync(
            engagementApi,
            composed,
            storefront,
            customerId,
            vendorId,
            cancellationToken);

        var cards = new List<ProductCardResponse>(composed.Count);
        foreach (ProductCardResponse card in composed)
        {
            bool? inStock = map.TryGetValue(card.Id, out bool available) ? available : null;
            cards.Add(card with { InStock = inStock });
        }

        return ToPage(cards, page, pageSize, totalCount);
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
        int totalCount) =>
        new(
            [.. cards.Select(GetProductsItemResponse.From)],
            page,
            pageSize,
            totalCount);

    private sealed record ProductStockRankRow(Guid Id, string Name);

    private static string ToJsonIds(IEnumerable<Guid>? ids) =>
        JsonSerializer.Serialize((ids ?? []).Where(id => id != Guid.Empty).Distinct());
}

