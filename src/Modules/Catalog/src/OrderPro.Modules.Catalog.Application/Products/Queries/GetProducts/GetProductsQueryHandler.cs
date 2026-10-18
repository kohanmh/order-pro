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

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;

internal sealed class GetProductsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserProductAccess productAccess,
    IAudienceCategoryLookupClient audienceLookup,
    IVendorProductCatalogClient vendorProductCatalog,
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
                OR p.Id IN (
                    SELECT TRY_CONVERT(uniqueidentifier, value)
                    FROM STRING_SPLIT(@VendorProductIds, ',')
                    WHERE TRY_CONVERT(uniqueidentifier, value) IS NOT NULL
                )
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

        Result<CatalogStorefrontContext?> storefront = await CatalogStorefrontScope.ResolveAsync(
            audienceLookup,
            request.CustomerId,
            request.StoreId,
            cancellationToken);
        if (storefront.IsFailure)
        {
            return Result.Failure<PaginatedResult<ProductCardResponse>>(storefront.Error);
        }

        if (request.StoreId != Guid.Empty && storefront.Value is null)
        {
            return new PaginatedResult<ProductCardResponse>([], page, pageSize, 0);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        Guid[]? categoryIds = null;
        string? categorySlug = string.IsNullOrWhiteSpace(request.CategorySlug)
            ? null
            : request.CategorySlug.Trim().ToLowerInvariant();
        if (categorySlug is not null)
        {
            const string treeSql = "SELECT Id, ParentId, Slug FROM [catalog].Categories WHERE IsActive = 1";
            List<CategoryTreeRow> tree = (await connection.QueryAsync<CategoryTreeRow>(treeSql)).AsList();
            HashSet<Guid> descendants = CatalogProductComposer.Descendants(tree, categorySlug);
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

        Guid? vendorId = request.VendorId is { } id && id != Guid.Empty ? id : null;
        string vendorProductIds = string.Empty;
        if (vendorId is not null)
        {
            Result<IReadOnlyList<Guid>> vendorProducts = await vendorProductCatalog.GetProductIdsAsync(
                vendorId.Value,
                cancellationToken);
            if (vendorProducts.IsFailure)
            {
                return Result.Failure<PaginatedResult<ProductCardResponse>>(vendorProducts.Error);
            }

            if (vendorProducts.Value.Count == 0)
            {
                return new PaginatedResult<ProductCardResponse>([], page, pageSize, 0);
            }

            vendorProductIds = string.Join(',', vendorProducts.Value);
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
        parameters.Add("SortByPrice", sortByPrice ? 1 : 0);
        parameters.Add("SortPriceDescending", sortPriceDescending ? 1 : 0);
        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);
        parameters.AddDynamicParams(CatalogStorefrontScope.AudienceParameters(storefront.Value));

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

        if (!sortByPrice && storefront.Value is not null && items.Count > 0)
        {
            items = await RankByStoreStockAsync(items, storefront.Value.StoreId, cancellationToken);
        }

        return new PaginatedResult<ProductCardResponse>(items.ToList(), page, pageSize, totalCount);
    }

    private async Task<IReadOnlyList<ProductCardResponse>> RankByStoreStockAsync(
        IReadOnlyList<ProductCardResponse> items,
        Guid storeId,
        CancellationToken cancellationToken)
    {
        List<(ProductCardResponse Card, bool Available)> ranked = new(items.Count);
        foreach (ProductCardResponse card in items)
        {
            Result<bool> stock = await audienceLookup.HasPositiveStockAsync(
                storeId,
                card.Id,
                cancellationToken);
            bool available = stock.IsSuccess && stock.Value;
            ranked.Add((card with { InStock = stock.IsSuccess ? stock.Value : null }, available));
        }

        return ranked
            .OrderByDescending(x => x.Available)
            .ThenBy(x => x.Card.SortOrder)
            .ThenBy(x => x.Card.Name, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.Card)
            .ToArray();
    }
}
