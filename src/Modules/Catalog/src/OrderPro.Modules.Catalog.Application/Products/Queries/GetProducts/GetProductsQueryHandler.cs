using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Customers;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;

internal sealed class GetProductsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserProductAccess productAccess,
    IAudienceCategoryLookupClient audienceLookup,
    ICustomerApi customerApi,
    IPricingApi pricingApi,
    IVendorProductCatalogClient vendorProductCatalog,
    IVendorListPriceClient vendorListPrices,
    IProductPricePreview pricePreview,
    IStorageProvider storage)
    : IQueryHandler<GetProductsQuery, PaginatedResult<ProductCardResponse>>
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
                    WHERE pc.ProductId = p.Id AND pc.CategoryId IN @CategoryIds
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
                OR p.Id IN @VendorProductIds
            )
            AND (
                @HasStoreBranchProducts = 0
                OR p.Id IN @StoreBranchProductIds
            )
            AND (
                @HasVisitorProducts = 0
                OR p.Id IN @VisitorProductIds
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
                                AND par.AudienceId IN @CustomerCategoryIds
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
                                AND par.AudienceId IN @StoreCategoryIds
                        )
                    )
                )
            )
        """;

    public async Task<Result<PaginatedResult<ProductCardResponse>>> Handle(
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
            return new PaginatedResult<ProductCardResponse>([], page, pageSize, 0);
        }

        Guid? vendorId = request.VendorId is { } id && id != Guid.Empty ? id : null;
        Task<Result<CatalogStorefrontContext?>> storefrontTask = CatalogStorefrontScope.ResolveAsync(
            audienceLookup,
            request.CustomerId,
            request.StoreId,
            cancellationToken);
        Task<Result<IReadOnlyList<Guid>>>? vendorProductsTask = vendorId is null
            ? null
            : vendorProductCatalog.GetProductIdsAsync(vendorId.Value, cancellationToken);

        Result<CatalogStorefrontContext?> storefront = await storefrontTask;
        if (storefront.IsFailure)
        {
            return Result.Failure<PaginatedResult<ProductCardResponse>>(storefront.Error);
        }

        if (request.StoreId != Guid.Empty && storefront.Value is null)
        {
            return new PaginatedResult<ProductCardResponse>([], page, pageSize, 0);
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
                return new PaginatedResult<ProductCardResponse>([], page, pageSize, 0);
            }

            categoryIds = [.. descendants];
        }

        Result<HashSet<Guid>?> allowed = await UserCategoryScope.ExpandAsync(
            productAccess,
            connection,
            request.UserId,
            cancellationToken);
        if (allowed.IsFailure)
        {
            return Result.Failure<PaginatedResult<ProductCardResponse>>(allowed.Error);
        }

        if (allowed.Value is not null)
        {
            categoryIds = categoryIds is null
                ? [.. allowed.Value]
                : [.. categoryIds.Where(allowed.Value.Contains)];
            if (categoryIds.Length == 0)
            {
                return new PaginatedResult<ProductCardResponse>([], page, pageSize, 0);
            }
        }

        string? brandSlug = string.IsNullOrWhiteSpace(request.BrandSlug)
            ? null
            : request.BrandSlug.Trim().ToLowerInvariant();

        Guid[] vendorProductIds = [Guid.Empty];
        if (vendorProductsTask is not null)
        {
            Result<IReadOnlyList<Guid>> vendorProducts = await vendorProductsTask;
            if (vendorProducts.IsFailure)
            {
                return Result.Failure<PaginatedResult<ProductCardResponse>>(vendorProducts.Error);
            }

            if (vendorProducts.Value.Count == 0)
            {
                return new PaginatedResult<ProductCardResponse>([], page, pageSize, 0);
            }

            vendorProductIds = [.. vendorProducts.Value];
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
                return new PaginatedResult<ProductCardResponse>([], page, pageSize, 0);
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
        parameters.Add("CategoryIds", categoryIds ?? [Guid.Empty]);
        parameters.Add("HasBrand", brandSlug is not null ? 1 : 0);
        parameters.Add("BrandSlug", brandSlug ?? string.Empty);
        parameters.Add("HasVendor", vendorId is not null ? 1 : 0);
        parameters.Add("VendorProductIds", vendorProductIds);
        parameters.Add("HasStoreBranchProducts", hasStoreBranchProducts ? 1 : 0);
        parameters.Add("StoreBranchProductIds", storeBranchProductIds);
        parameters.Add("HasVisitorProducts", request.VisitorProductIds is null ? 0 : 1);
        parameters.Add("VisitorProductIds", request.VisitorProductIds?.ToArray() ?? [Guid.Empty]);
        parameters.Add("SortByPrice", sortByPrice ? 1 : 0);
        parameters.Add("SortPriceDescending", sortPriceDescending ? 1 : 0);
        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);
        parameters.AddDynamicParams(CatalogStorefrontScope.AudienceParameters(storefront.Value));

        bool rankByStock = !sortByPrice && storefront.Value is not null;
        if (rankByStock)
        {
            Result<PaginatedResult<ProductCardResponse>> ranked = await RankStorefrontPageAsync(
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
            return ranked;
        }

        const string countSql = "SELECT COUNT(*) " + BaseSql + ";";
        int totalCount = await connection.ExecuteScalarAsync<int>(countSql, parameters);

        string dataSql =
            "SELECT "
            + CatalogProductComposer.CardColumns
            + " "
            + BaseSql
            + """
             ORDER BY
                CASE WHEN @SortByPrice = 1 AND @SortPriceDescending = 1 THEN p.BasePrice END DESC,
                CASE WHEN @SortByPrice = 1 AND @SortPriceDescending = 0 THEN p.BasePrice END ASC,
                p.Name ASC
             OFFSET @Offset ROWS
             FETCH NEXT @PageSize ROWS ONLY;
             """;

        List<ProductCardRow> rows = (await connection.QueryAsync<ProductCardRow>(dataSql, parameters)).AsList();
        IReadOnlyList<ProductCardResponse> items =
            await CatalogProductComposer.ComposeAsync(connection, request.UserId, rows, storage);
        items = await ProductCardVendorPrices.ApplyAsync(
            vendorListPrices,
            items,
            request.VendorId,
            request.CustomerId,
            request.StoreId,
            cancellationToken);
        items = await ProductCardDiscounts.ApplyAsync(
            pricePreview,
            items,
            storefront.Value,
            request.CustomerId,
            request.VendorId,
            cancellationToken);

        if (storefront.Value is not null && storeBranchProducts is not null)
        {
            Result<IReadOnlyDictionary<Guid, bool>> stock = await LoadStockMapAsync(
                storefront.Value.StoreId,
                storeBranchProducts,
                items.Select(item => item.Id),
                cancellationToken);
            items =
            [
                .. items.Select(item => item with
                {
                    InStock = stock.IsSuccess && stock.Value.TryGetValue(item.Id, out bool available)
                        ? available
                        : null
                })
            ];
        }

        return new PaginatedResult<ProductCardResponse>(items.ToList(), page, pageSize, totalCount);
    }

    private async Task<Result<PaginatedResult<ProductCardResponse>>> RankStorefrontPageAsync(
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
        const string candidateSql =
            "SELECT p.[Id], p.[SortOrder], p.[Name] "
            + BaseSql
            + " ORDER BY p.[SortOrder] ASC, p.[Name] ASC;";

        List<ProductStockRankRow> candidates =
            (await connection.QueryAsync<ProductStockRankRow>(candidateSql, parameters)).AsList();
        if (candidates.Count == 0)
        {
            return new PaginatedResult<ProductCardResponse>([], page, pageSize, 0);
        }

        Result<IReadOnlyDictionary<Guid, bool>> stock = await LoadStockMapAsync(
            storefront.StoreId,
            storeBranchProducts,
            candidates.Select(row => row.Id),
            cancellationToken);
        IReadOnlyDictionary<Guid, bool> map = stock.IsSuccess
            ? stock.Value
            : new Dictionary<Guid, bool>();

        Guid[] pageIds =
        [
            .. candidates
                .Select(row =>
                {
                    bool available = stock.IsSuccess
                        && map.TryGetValue(row.Id, out bool inStock)
                        && inStock;
                    return (row.Id, row.SortOrder, row.Name, available);
                })
                .OrderByDescending(x => x.available)
                .ThenBy(x => x.SortOrder)
                .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => x.Id)
        ];

        if (pageIds.Length == 0)
        {
            return new PaginatedResult<ProductCardResponse>([], page, pageSize, candidates.Count);
        }

        IReadOnlyList<ProductCardRow> loaded =
            await CatalogProductComposer.LoadActiveByIdsAsync(connection, pageIds);
        var byId = loaded.ToDictionary(row => row.Id);
        List<ProductCardRow> orderedRows = [];
        foreach (Guid id in pageIds)
        {
            if (byId.TryGetValue(id, out ProductCardRow? row))
            {
                orderedRows.Add(row);
            }
        }

        IReadOnlyList<ProductCardResponse> composed =
            await CatalogProductComposer.ComposeAsync(connection, userId, orderedRows, storage);
        composed = await ProductCardVendorPrices.ApplyAsync(
            vendorListPrices,
            composed,
            vendorId,
            customerId,
            storefront.StoreId,
            cancellationToken);
        composed = await ProductCardDiscounts.ApplyAsync(
            pricePreview,
            composed,
            storefront,
            customerId,
            vendorId,
            cancellationToken);

        var items = new List<ProductCardResponse>(composed.Count);
        foreach (ProductCardResponse card in composed)
        {
            bool? inStock = stock.IsSuccess && map.TryGetValue(card.Id, out bool available)
                ? available
                : null;
            items.Add(card with { InStock = inStock });
        }

        return new PaginatedResult<ProductCardResponse>(items, page, pageSize, candidates.Count);
    }

    private Task<Result<IReadOnlyDictionary<Guid, bool>>> LoadStockMapAsync(
        Guid storeId,
        StoreProductScope storeBranchProducts,
        IEnumerable<Guid> productIds,
        CancellationToken cancellationToken)
    {
        BranchProductAvailabilityScope[] scopes =
            StoreBranchProductResolver.AvailabilityScopes(storeBranchProducts, productIds);

        return audienceLookup.GetPositiveStockMapAsync(storeId, scopes, cancellationToken);
    }

    private sealed record ProductStockRankRow(Guid Id, int SortOrder, string Name);
}

