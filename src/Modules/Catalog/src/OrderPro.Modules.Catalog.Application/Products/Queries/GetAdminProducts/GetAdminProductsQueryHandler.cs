using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string baseSql =
            """
            FROM [catalog].Products AS p
            WHERE
                @Search IS NULL
                OR @Search = ''
                OR p.Name LIKE '%' + @Search + '%'
                OR p.Slug LIKE '%' + @Search + '%'
                OR p.Sku LIKE '%' + @Search + '%'
                OR p.Barcode LIKE '%' + @Search + '%'
                OR p.SearchName LIKE '%' + @Search + '%'
                OR (@Normalized <> '' AND p.SearchName LIKE '%' + @Normalized + '%')
            """;

        string countSql = $"SELECT COUNT(*) {baseSql};";
        int totalCount = await connection.ExecuteScalarAsync<int>(
            countSql,
            new { Search = term, Normalized = normalized });

        string dataSql =
            $"""
            SELECT
                p.Id,
                p.Name,
                p.Slug,
                p.Sku,
                p.Barcode,
                p.BrandId,
                p.TaxRateId,
                p.Description,
                p.Unit,
                p.MinOrderQuantity,
                p.MaxOrderQuantity,
                p.PackSize,
                p.PiecesPerCarton,
                p.BasePrice,
                p.IsActive,
                p.IsFeatured,
                p.SortOrder,
                p.OutsourceId,
                p.CreatedAtUtc,
                p.UpdatedAtUtc,
                p.RowVersion
            {baseSql}
            ORDER BY p.SortOrder ASC, p.Name ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new
        {
            Search = term,
            Normalized = normalized,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        List<ProductAdminRow> rows = (await connection.QueryAsync<ProductAdminRow>(dataSql, parameters)).AsList();
        List<ProductAdminResponse> items = await ProductAdminComposer.ComposeAsync(connection, rows);

        return new PaginatedResult<ProductAdminResponse>(items, page, pageSize, totalCount);
    }
}
