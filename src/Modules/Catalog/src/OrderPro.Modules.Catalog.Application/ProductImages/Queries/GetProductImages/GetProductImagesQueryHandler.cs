using OrderPro.Modules.Catalog.Domain.Products;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.ProductImages.Queries.GetAdminProductImages;
using OrderPro.Modules.Catalog.Application.ProductImages.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Queries.GetProductImages;

internal sealed class GetProductImagesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStorageProvider storage)
    : IQueryHandler<GetProductImagesQuery, PaginatedResult<ProductImageAdminResponse>>
{
    public async Task<Result<PaginatedResult<ProductImageAdminResponse>>> Handle(
        GetProductImagesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string existsSql =
            """
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM [catalog].Products WHERE Id = @ProductId
            ) THEN 1 ELSE 0 END;
            """;

        bool exists = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(existsSql, new { request.ProductId }, cancellationToken: cancellationToken));
        if (!exists)
        {
            return Result.Failure<PaginatedResult<ProductImageAdminResponse>>(
                ProductErrors.NotFound(request.ProductId));
        }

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
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            countSql,
            new { request.ProductId, Search = term }, cancellationToken: cancellationToken));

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
            request.ProductId,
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
