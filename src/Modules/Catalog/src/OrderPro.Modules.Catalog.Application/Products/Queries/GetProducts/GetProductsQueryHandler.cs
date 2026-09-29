using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;

internal sealed class GetProductsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserProductAccess productAccess)
    : IQueryHandler<GetProductsQuery, PaginatedResult<ProductCardResponse>>
{
    public async Task<Result<PaginatedResult<ProductCardResponse>>> Handle(
        GetProductsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = CatalogPaging.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm,
            defaultPageSize: 10);

        string normalized = CatalogProductComposer.SearchName(term);
        if (normalized.Length == 1)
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

        bool hasSearch = normalized.Length > 0;
        bool contains = normalized.Length >= 4;
        string skuPrefix = normalized.ToUpperInvariant();

        const string baseSql =
            """
            FROM [catalog].Products AS p
            WHERE p.IsActive = 1
                AND (
                    @HasSearch = 0
                    OR p.Sku LIKE @SkuPrefix + '%'
                    OR p.Barcode LIKE @BarcodePrefix + '%'
                    OR p.SearchName LIKE @Normalized + '%'
                    OR (@UseContains = 1 AND p.SearchName LIKE '%' + @Normalized + '%')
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
            """;

        var parameters = new
        {
            HasSearch = hasSearch ? 1 : 0,
            SkuPrefix = skuPrefix,
            BarcodePrefix = normalized,
            Normalized = normalized,
            UseContains = contains ? 1 : 0,
            HasCategory = categoryIds is not null ? 1 : 0,
            CategoryIds = categoryIds ?? [Guid.Empty],
            HasBrand = brandSlug is not null ? 1 : 0,
            BrandSlug = brandSlug ?? string.Empty,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await connection.ExecuteScalarAsync<int>($"SELECT COUNT(*) {baseSql};", parameters);

        string dataSql =
            $"""
            SELECT
                {CatalogProductComposer.CardColumns}
            {baseSql}
            ORDER BY p.Name ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<ProductCardRow> rows = (await connection.QueryAsync<ProductCardRow>(dataSql, parameters)).AsList();
        IReadOnlyList<ProductCardResponse> items =
            await CatalogProductComposer.ComposeAsync(connection, request.UserId, rows);

        return new PaginatedResult<ProductCardResponse>(items.ToList(), page, pageSize, totalCount);
    }
}
