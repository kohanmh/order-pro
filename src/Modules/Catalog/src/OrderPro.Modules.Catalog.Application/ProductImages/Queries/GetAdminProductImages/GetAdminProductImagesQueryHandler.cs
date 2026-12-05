using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.ProductImages.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Queries.GetAdminProductImages;

internal sealed class GetAdminProductImagesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStorageProvider storage)
    : IQueryHandler<GetAdminProductImagesQuery, PaginatedResult<ProductImageAdminResponse>>
{
    public async Task<Result<PaginatedResult<ProductImageAdminResponse>>> Handle(
        GetAdminProductImagesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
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
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(countSql, new { Search = term }, cancellationToken: cancellationToken));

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

        List<ProductImageAdminRow> rows =
            (await connection.QueryAsync<ProductImageAdminRow>(new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).AsList();
        var items = rows.Select(row => ProductImageAdminMapping.Map(row, storage)).ToList();

        return new PaginatedResult<ProductImageAdminResponse>(items, page, pageSize, totalCount);
    }
}
