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
        const string whereSql =
            """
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

        string countSql = $"SELECT COUNT(*) FROM [catalog].Products AS p {whereSql};";
        int totalCount = await connection.ExecuteScalarAsync<int>(
            countSql,
            new { Search = term, Normalized = normalized });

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
                p.[RowVersion]
            FROM [catalog].Products AS p
            LEFT JOIN [catalog].Brands AS b ON b.Id = p.BrandId
            LEFT JOIN [catalog].TaxRates AS t ON t.Id = p.TaxRateId
            {whereSql}
            ORDER BY p.Name ASC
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
