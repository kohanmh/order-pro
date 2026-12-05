using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSectionProducts;

internal sealed class GetAdminHomepageSectionProductsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminHomepageSectionProductsQuery, PaginatedResult<HomepageSectionProductAdminResponse>>
{
    public async Task<Result<PaginatedResult<HomepageSectionProductAdminResponse>>> Handle(
        GetAdminHomepageSectionProductsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        Guid? sectionId = request.SectionId is Guid sid && sid != Guid.Empty ? sid : null;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            """
            FROM [catalog].HomepageSectionProducts AS sp
            INNER JOIN [catalog].HomepageSections AS s ON s.Id = sp.SectionId
            INNER JOIN [catalog].Products AS p ON p.Id = sp.ProductId
            WHERE
                (@SectionId IS NULL OR sp.SectionId = @SectionId)
                AND (
                    @Search IS NULL
                    OR @Search = ''
                    OR s.Title LIKE '%' + @Search + '%'
                    OR p.Name LIKE '%' + @Search + '%'
                    OR p.Sku LIKE '%' + @Search + '%'
                )
            """;

        var filter = new
        {
            SectionId = sectionId,
            Search = term,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(*) {baseSql};", filter, cancellationToken: cancellationToken));
        string dataSql =
            $"""
            SELECT
                sp.Id,
                s.Title,
                p.Id AS ProductId,
                p.Name AS ProductName,
                p.Sku AS ProductSku
            {baseSql}
            ORDER BY s.SortOrder ASC, s.Title ASC, s.Id ASC, sp.SortOrder ASC, p.Name ASC, p.Id ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<Row> rows = (await connection.QueryAsync<Row>(new CommandDefinition(dataSql, filter, cancellationToken: cancellationToken))).AsList();
        List<HomepageSectionProductAdminResponse> items =
        [
            .. rows.Select(r => new HomepageSectionProductAdminResponse(
                r.Id,
                r.Title,
                new HomepageSectionProductRef(r.ProductId, r.ProductName, r.ProductSku)))
        ];

        return new PaginatedResult<HomepageSectionProductAdminResponse>(items, page, pageSize, totalCount);
    }

    private sealed record Row(
        Guid Id,
        string Title,
        Guid ProductId,
        string ProductName,
        string ProductSku);
}
