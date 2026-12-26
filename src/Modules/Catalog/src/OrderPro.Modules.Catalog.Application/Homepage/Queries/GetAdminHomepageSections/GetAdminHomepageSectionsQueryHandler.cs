using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSections;

internal sealed class GetAdminHomepageSectionsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminHomepageSectionsQuery, PaginatedResult<HomepageSectionAdminResponse>>
{
    public async Task<Result<PaginatedResult<HomepageSectionAdminResponse>>> Handle(
        GetAdminHomepageSectionsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            """
            FROM [catalog].HomepageSections AS s
            WHERE
                @Search IS NULL
                OR @Search = ''
                OR s.Title LIKE '%' + @Search + '%'
                OR s.DisplayType LIKE '%' + @Search + '%'
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {baseSql};",
            new { Search = term }, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                s.Id,
                s.Title,
                s.DisplayType,
                s.MaxProducts,
                s.IsActive,
                s.StartsAtUtc,
                s.EndsAtUtc,
                s.RowVersion
            {baseSql}
            ORDER BY s.SortOrder ASC, s.Title ASC, s.Id ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize };
        List<SectionRow> rows = (await connection.QueryAsync<SectionRow>(new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).AsList();
        List<HomepageSectionAdminResponse> items =
            await HomepageSectionAdminMapper.MapAsync(rows);

        return new PaginatedResult<HomepageSectionAdminResponse>(items, page, pageSize, totalCount);
    }
}
