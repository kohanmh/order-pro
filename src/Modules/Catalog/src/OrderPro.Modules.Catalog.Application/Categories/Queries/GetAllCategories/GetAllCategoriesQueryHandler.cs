using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;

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
            ORDER BY c.[Name] ASC, c.[Id] ASC;
            """;

        List<AllCategoryResponse> items = (await connection.QueryAsync<AllCategoryResponse>(
            new CommandDefinition(
                sql,
                new { request.ParentId },
                cancellationToken: cancellationToken)))
            .AsList();

        return items
            .Select(x => x with
            {
                ImagePath = string.IsNullOrWhiteSpace(x.ImagePath) ? null : storage.ToPublicPath(x.ImagePath)
            })
            .ToList();
    }
}
