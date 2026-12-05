using OrderPro.Modules.Catalog.Domain.Search;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetIntelligenceProducts;

internal sealed class GetIntelligenceProductsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetIntelligenceProductsQuery, PaginatedResult<IntelligenceProductResponse>>
{
    public async Task<Result<PaginatedResult<IntelligenceProductResponse>>> Handle(
        GetIntelligenceProductsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        string normalized = PersianSearchNormalizer.NormalizeCollapsed(term);
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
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

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {baseSql};",
            new { Search = term, Normalized = normalized }, cancellationToken: cancellationToken));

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

        List<ProductAdminRow> rows = (await connection.QueryAsync<ProductAdminRow>(new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).AsList();
        List<IntelligenceProductResponse> items =
            await IntelligenceProductMapper.MapAsync(connection, rows, cancellationToken);

        return new PaginatedResult<IntelligenceProductResponse>(items, page, pageSize, totalCount);
    }
}
