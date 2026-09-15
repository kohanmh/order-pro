using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.ProductImages.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Queries.GetAdminProductImages;

internal sealed class GetAdminProductImagesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminProductImagesQuery, PaginatedResult<ProductImageAdminResponse>>
{
    public async Task<Result<PaginatedResult<ProductImageAdminResponse>>> Handle(
        GetAdminProductImagesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = CatalogPaging.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string baseSql =
            """
            FROM [catalog].ProductImages AS i
            WHERE
                i.IsArchived = 0
                AND (
                    @Search IS NULL
                    OR @Search = ''
                    OR i.ImagePath LIKE '%' + @Search + '%'
                    OR i.AltText LIKE '%' + @Search + '%')
            """;

        string countSql = $"SELECT COUNT(*) {baseSql};";
        int totalCount = await connection.ExecuteScalarAsync<int>(countSql, new { Search = term });

        string dataSql =
            $"""
            SELECT
                i.Id,
                i.ProductId,
                i.ImagePath,
                i.AltText,
                i.IsPrimary,
                i.SortOrder,
                i.RowVersion
            {baseSql}
            ORDER BY i.ProductId ASC, i.SortOrder ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new
        {
            Search = term,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        List<ProductImageAdminRow> rows =
            (await connection.QueryAsync<ProductImageAdminRow>(dataSql, parameters)).AsList();
        var items = rows.Select(ProductImageAdminMapping.Map).ToList();

        return new PaginatedResult<ProductImageAdminResponse>(items, page, pageSize, totalCount);
    }
}
