using OrderPro.Modules.Catalog.Domain.Search;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.Categories.Queries.GetCategories;

namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetRootCategories;

internal sealed class GetRootCategoriesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStorageProvider storage)
    : IQueryHandler<GetRootCategoriesQuery, PaginatedResult<CategoryItemResponse>>
{
    public async Task<Result<PaginatedResult<CategoryItemResponse>>> Handle(
        GetRootCategoriesQuery request,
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
            FROM [catalog].Categories AS c
            WHERE
                c.ParentId IS NULL
                AND c.IsActive = 1
                AND (
                    @Search IS NULL
                    OR @Search = ''
                    OR c.Name LIKE '%' + @Search + '%'
                    OR c.Slug LIKE '%' + @Search + '%'
                    OR (@Normalized <> '' AND c.SearchName LIKE '%' + @Normalized + '%'))
            """;

        string countSql = $"SELECT COUNT(*) {baseSql};";
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            countSql,
            new { Search = term, Normalized = normalized }, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                c.Id,
                c.Name,
                c.Slug,
                c.ParentId,
                c.ImagePath,
                c.IsActive,
                c.RowVersion
            {baseSql}
            ORDER BY c.Name ASC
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

        List<CategoryRow> rows = (await connection.QueryAsync<CategoryRow>(new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).AsList();
      
        var items = rows.Select(x => new CategoryItemResponse(
            x.Id,
            x.Name,
            x.Slug,
            x.ParentId,
            storage.ToPublicPath(x.ImagePath),
            x.IsActive,
            Convert.ToBase64String(x.RowVersion))).ToList();

        return new PaginatedResult<CategoryItemResponse>(items, page, pageSize, totalCount);
    }


    private sealed record CategoryRow(
        Guid Id,
        string Name,
        string Slug,
        Guid? ParentId,
        string ImagePath,
        bool IsActive,
        byte[] RowVersion);

    private sealed record RestrictionRow(Guid CategoryId, string Kind, Guid MethodId);
}
