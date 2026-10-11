using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Search;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProducts;

internal sealed class GetAdminProductsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminProductsQuery, PaginatedResult<ProductAdminResponse>>
{
    public async Task<Result<PaginatedResult<ProductAdminResponse>>> Handle(
        GetAdminProductsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = CatalogPaging.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        string normalized = PersianSearchNormalizer.NormalizeCollapsed(term);

        string? unit = null;
        if (!string.IsNullOrWhiteSpace(request.Unit))
        {
            if (!Enum.TryParse(request.Unit.Trim(), true, out ProductUnit parsedUnit) || !Enum.IsDefined(parsedUnit))
            {
                return Result.Failure<PaginatedResult<ProductAdminResponse>>(ProductErrors.InvalidUnit);
            }

            unit = parsedUnit.ToString();
        }

        string sortKey = "name";
        bool sortDescending = false;
        if (!string.IsNullOrWhiteSpace(request.SortBy))
        {
            string? resolvedKey = ResolveSortKey(request.SortBy.Trim());
            if (resolvedKey is null)
            {
                return Result.Failure<PaginatedResult<ProductAdminResponse>>(ProductErrors.InvalidSortField);
            }

            bool? descending = ResolveSortDescending(request.SortDirection);
            if (descending is null)
            {
                return Result.Failure<PaginatedResult<ProductAdminResponse>>(ProductErrors.InvalidSortDirection);
            }

            sortKey = resolvedKey;
            sortDescending = descending.Value;
        }

        Guid? categoryId = request.CategoryId is { } category && category != Guid.Empty ? category : null;
        Guid? brandId = request.BrandId is { } brand && brand != Guid.Empty ? brand : null;
        Guid? taxRateId = request.TaxRateId is { } taxRate && taxRate != Guid.Empty ? taxRate : null;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string whereSql =
            """
            WHERE
                (
                    @Search IS NULL
                    OR @Search = ''
                    OR p.Name LIKE '%' + @Search + '%'
                    OR p.Slug LIKE '%' + @Search + '%'
                    OR p.Sku LIKE '%' + @Search + '%'
                    OR p.Barcode LIKE '%' + @Search + '%'
                    OR p.SearchName LIKE '%' + @Search + '%'
                    OR (@Normalized <> '' AND p.SearchName LIKE '%' + @Normalized + '%')
                )
                AND (
                    @HasImage IS NULL
                    OR (
                        @HasImage = 1
                        AND EXISTS (
                            SELECT 1
                            FROM [catalog].ProductImages AS i
                            WHERE i.ProductId = p.Id
                              AND i.IsPrimary = 1
                              AND i.IsArchived = 0
                        )
                    )
                    OR (
                        @HasImage = 0
                        AND NOT EXISTS (
                            SELECT 1
                            FROM [catalog].ProductImages AS i
                            WHERE i.ProductId = p.Id
                              AND i.IsPrimary = 1
                              AND i.IsArchived = 0
                        )
                    )
                )
                AND (
                    @CategoryId IS NULL
                    OR EXISTS (
                        SELECT 1
                        FROM [catalog].ProductCategories AS pc
                        WHERE pc.ProductId = p.Id
                          AND pc.CategoryId = @CategoryId
                    )
                )
                AND (@BrandId IS NULL OR p.BrandId = @BrandId)
                AND (@TaxRateId IS NULL OR p.TaxRateId = @TaxRateId)
                AND (@IsActive IS NULL OR p.IsActive = @IsActive)
                AND (@Unit IS NULL OR p.Unit = @Unit)
            """;

        string countSql = $"SELECT COUNT(*) FROM [catalog].Products AS p {whereSql};";
        int totalCount = await connection.ExecuteScalarAsync<int>(
            countSql,
            new
            {
                Search = term,
                Normalized = normalized,
                request.HasImage,
                CategoryId = categoryId,
                BrandId = brandId,
                TaxRateId = taxRateId,
                request.IsActive,
                Unit = unit
            });

        string dataSql =
            $"""
            SELECT
                p.[Id],
                p.[Name],
                p.[Sku],
                p.[BrandId],
                b.[Name] AS BrandName,
                p.[TaxRateId],
                t.[Name] AS TaxRateName,
                t.[Percent] AS TaxRatePercent,
                p.[Unit],
                p.[PackSize],
                p.[PiecesPerCarton],
                p.[BasePrice],
                p.[IsActive],
                p.[IsFeatured],
                p.[RowVersion],
                img.[ImagePath]
            FROM [catalog].Products AS p
            LEFT JOIN [catalog].Brands AS b ON b.Id = p.BrandId
            LEFT JOIN [catalog].TaxRates AS t ON t.Id = p.TaxRateId
            OUTER APPLY (
                SELECT TOP (1) i.[ImagePath]
                FROM [catalog].ProductImages AS i
                WHERE i.ProductId = p.Id
                  AND i.IsPrimary = 1
                  AND i.IsArchived = 0
                ORDER BY i.SortOrder, i.Id
            ) AS img
            {whereSql}
            ORDER BY
                CASE WHEN @SortDesc = 0 AND @SortKey = 'name' THEN p.Name END ASC,
                CASE WHEN @SortDesc = 1 AND @SortKey = 'name' THEN p.Name END DESC,
                CASE WHEN @SortDesc = 0 AND @SortKey = 'sku' THEN p.Sku END ASC,
                CASE WHEN @SortDesc = 1 AND @SortKey = 'sku' THEN p.Sku END DESC,
                CASE WHEN @SortDesc = 0 AND @SortKey = 'price' THEN p.BasePrice END ASC,
                CASE WHEN @SortDesc = 1 AND @SortKey = 'price' THEN p.BasePrice END DESC,
                CASE WHEN @SortDesc = 0 AND @SortKey = 'unit' THEN p.Unit END ASC,
                CASE WHEN @SortDesc = 1 AND @SortKey = 'unit' THEN p.Unit END DESC,
                CASE WHEN @SortDesc = 0 AND @SortKey = 'packSize' THEN p.PackSize END ASC,
                CASE WHEN @SortDesc = 1 AND @SortKey = 'packSize' THEN p.PackSize END DESC,
                CASE WHEN @SortDesc = 0 AND @SortKey = 'isActive' THEN p.IsActive END ASC,
                CASE WHEN @SortDesc = 1 AND @SortKey = 'isActive' THEN p.IsActive END DESC,
                CASE WHEN @SortDesc = 0 AND @SortKey = 'brand' THEN b.Name END ASC,
                CASE WHEN @SortDesc = 1 AND @SortKey = 'brand' THEN b.Name END DESC,
                CASE WHEN @SortDesc = 0 AND @SortKey = 'taxRate' THEN t.[Percent] END ASC,
                CASE WHEN @SortDesc = 1 AND @SortKey = 'taxRate' THEN t.[Percent] END DESC,
                CASE WHEN @SortDesc = 0 THEN p.Id END ASC,
                CASE WHEN @SortDesc = 1 THEN p.Id END DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new
        {
            Search = term,
            Normalized = normalized,
            request.HasImage,
            CategoryId = categoryId,
            BrandId = brandId,
            TaxRateId = taxRateId,
            request.IsActive,
            Unit = unit,
            SortKey = sortKey,
            SortDesc = sortDescending,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        List<ProductAdminRow> rows = (await connection.QueryAsync<ProductAdminRow>(dataSql, parameters)).AsList();
        List<ProductAdminResponse> items = await ProductAdminComposer.ComposeAsync(connection, rows);

        return new PaginatedResult<ProductAdminResponse>(items, page, pageSize, totalCount);
    }

    private static string? ResolveSortKey(string sortBy) =>
        sortBy.ToUpperInvariant() switch
        {
            "NAME" => "name",
            "SKU" => "sku",
            "PRICE" => "price",
            "UNIT" => "unit",
            "PACKSIZE" => "packSize",
            "ISACTIVE" => "isActive",
            "BRAND" => "brand",
            "TAXRATE" => "taxRate",
            _ => null
        };

    private static bool? ResolveSortDescending(string? sortDirection) =>
        string.IsNullOrWhiteSpace(sortDirection)
            ? false
            : sortDirection.Trim().ToUpperInvariant() switch
            {
                "ASC" => false,
                "DESC" => true,
                _ => null
            };
}
