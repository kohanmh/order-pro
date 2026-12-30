using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Catalog.Application.ProductImages.Queries;
using OrderPro.Modules.Catalog.Application.ProductImages.Queries.GetAdminProductImage;
using OrderPro.Modules.Catalog.Application.ProductImages.Queries.GetAdminProductImages;
using OrderPro.Modules.Catalog.Application.ProductImages.Queries.Shared;

namespace OrderPro.Modules.Catalog.Infrastructure.ProductImages;

internal sealed class ProductImageQueryRepository(IDapperQueryExecutor<CatalogQueryModule> executor) : IProductImageQueryRepository
{
    public async Task<(int TotalCount, List<ProductImageAdminRow> Items)> GetAdminProductImagesAsync(string term, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [catalog].ProductImages AS i
            INNER JOIN [catalog].Products AS p ON p.Id = i.ProductId
            WHERE
                i.IsArchived = 0
                AND (
                    @Search IS NULL
                    OR @Search = ''
                    OR i.ImagePath LIKE '%' + @Search + '%'
                    OR i.AltText LIKE '%' + @Search + '%'
                    OR p.Name LIKE '%' + @Search + '%'
                    OR p.Sku LIKE '%' + @Search + '%')
            """;

        string countSql = $"SELECT COUNT(*) {baseSql};";
        string dataSql =
            $"""
            SELECT
                i.Id,
                i.ProductId,
                i.ImagePath,
                i.AltText,
                i.IsPrimary,
                i.SortOrder,
                i.RowVersion,
                p.Name AS ProductName,
                p.Sku AS ProductSku
            {baseSql}
            ORDER BY i.IsPrimary DESC, i.SortOrder ASC, p.Name ASC, i.Id ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new
        {
            Search = term,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        (int totalCount, IReadOnlyList<ProductImageAdminRow> items) = await executor.QueryPageAsync<ProductImageAdminRow>(
            QueryConsistency.Eventual, "catalog.GetAdminProductImages",
            countSql + dataSql, parameters, cancellationToken);

        return (totalCount, items.ToList());
    }

    public async Task<ProductImageAdminRow?> GetAdminProductImageAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                i.Id,
                i.ProductId,
                i.ImagePath,
                i.AltText,
                i.IsPrimary,
                i.SortOrder,
                i.RowVersion,
                p.Name AS ProductName,
                p.Sku AS ProductSku
            FROM [catalog].ProductImages AS i
            INNER JOIN [catalog].Products AS p ON p.Id = i.ProductId
            WHERE i.Id = @Id AND i.IsArchived = 0;
            """;

        ProductImageAdminRow? row =
            await executor.QuerySingleOrDefaultAsync<ProductImageAdminRow>(
            QueryConsistency.Eventual, "catalog.GetAdminProductImage",
            sql, new { Id = id }, cancellationToken);

        return row;
    }

    public Task<bool> ProductExistsAsync(Guid productId, CancellationToken cancellationToken)
    {
        const string existsSql =
            """
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM [catalog].Products WHERE Id = @ProductId
            ) THEN 1 ELSE 0 END;
            """;

        return executor.ExecuteScalarAsync<bool>(QueryConsistency.Eventual, "catalog.ProductImages.Exists",
            existsSql, new { ProductId = productId }, cancellationToken);
    }

    public Task<(int TotalCount, IReadOnlyList<ProductImageAdminRow> Items)> GetProductImagesAsync(
        Guid productId, string term, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [catalog].ProductImages AS i
            INNER JOIN [catalog].Products AS p ON p.Id = i.ProductId
            WHERE
                i.ProductId = @ProductId
                AND i.IsArchived = 0
                AND (
                    @Search IS NULL
                    OR @Search = ''
                    OR i.ImagePath LIKE '%' + @Search + '%'
                    OR i.AltText LIKE '%' + @Search + '%')
            """;

        string countSql = $"SELECT COUNT(*) {baseSql};";
        string dataSql =
            $"""
            SELECT
                i.Id,
                i.ProductId,
                i.ImagePath,
                i.AltText,
                i.IsPrimary,
                i.SortOrder,
                i.RowVersion,
                p.Name AS ProductName,
                p.Sku AS ProductSku
            {baseSql}
            ORDER BY i.IsPrimary DESC, i.SortOrder ASC, i.Id ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new
        {
            ProductId = productId,
            Search = term,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        return executor.QueryPageAsync<ProductImageAdminRow>(QueryConsistency.Eventual, "catalog.ProductImages.Page",
            countSql + dataSql, parameters, cancellationToken);
    }
}
