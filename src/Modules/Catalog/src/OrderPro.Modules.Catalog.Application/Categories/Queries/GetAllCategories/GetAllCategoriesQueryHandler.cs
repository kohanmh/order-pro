using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;

namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetAllCategories;

internal sealed class GetAllCategoriesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStorageProvider storage)
    : IQueryHandler<GetAllCategoriesQuery, IReadOnlyList<AllCategoryResponse>>
{
    public async Task<Result<IReadOnlyList<AllCategoryResponse>>> Handle(
        GetAllCategoriesQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            """
            SELECT
                c.[Id],
                c.[Name],
                c.[Slug],
                c.[ParentId],
                c.[ImagePath]
            FROM [catalog].Categories AS c
            WHERE c.[IsActive] = 1
              AND (
                    (@ParentId IS NULL AND c.[ParentId] IS NULL)
                    OR (@ParentId IS NOT NULL AND c.[ParentId] = @ParentId)
                  )
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), c.[Id]) LIKE N'%' + @Search + N'%'
                    OR LOWER(c.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(c.[Slug]) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            ORDER BY c.[Name] ASC, c.[Id] ASC;
            """;

        List<AllCategoryResponse> items = (await connection.QueryAsync<AllCategoryResponse>(
            new CommandDefinition(sql, new { request.ParentId, Search = search }, cancellationToken: cancellationToken)))
            .AsList();

        return items
            .Select(x => x with { ImagePath = string.IsNullOrWhiteSpace(x.ImagePath) ? null : storage.ToPublicPath(x.ImagePath) })
            .ToList();
    }
}
