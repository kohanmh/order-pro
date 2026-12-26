using OrderPro.Modules.Customers.Domain.Stores;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreCategories;

internal sealed class GetStoreCategoriesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetStoreCategoriesQuery, IReadOnlyList<StoreCategoryResponse>>
{
    public async Task<Result<IReadOnlyList<StoreCategoryResponse>>> Handle(
        GetStoreCategoriesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string existsSql =
            """
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM [customers].Stores WHERE Id = @StoreId
            ) THEN 1 ELSE 0 END;
            """;

        int exists = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(existsSql, new { request.StoreId }, cancellationToken: cancellationToken));
        if (exists == 0)
        {
            return Result.Failure<IReadOnlyList<StoreCategoryResponse>>(StoreErrors.NotFound(request.StoreId));
        }

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        const string sql =
            """
            SELECT
                sc.[Id],
                sc.[Name]
            FROM [customers].StoreCategoryMemberships AS m
            INNER JOIN [customers].StoreCategories AS sc ON sc.Id = m.CategoryId
            WHERE m.StoreId = @StoreId
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), sc.[Id]) LIKE N'%' + @Search + N'%'
                    OR LOWER(sc.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            ORDER BY sc.[Name] ASC;
            """;

        List<StoreCategoryResponse> items = (await connection.QueryAsync<StoreCategoryResponse>(
            new CommandDefinition(sql, new { request.StoreId, Search = search }, cancellationToken: cancellationToken)))
            .AsList();

        return items;
    }
}
