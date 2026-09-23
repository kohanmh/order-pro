using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Queries.SearchStoreCategories;

internal sealed class SearchStoreCategoriesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<SearchStoreCategoriesQuery, IReadOnlyList<SearchStoreCategoryResponse>>
{
    private const int MaxLimit = 50;
    private const int DefaultLimit = 20;

    public async Task<Result<IReadOnlyList<SearchStoreCategoryResponse>>> Handle(
        SearchStoreCategoriesQuery request,
        CancellationToken cancellationToken)
    {
        int limit = request.Limit switch
        {
            < 1 => DefaultLimit,
            > MaxLimit => MaxLimit,
            _ => request.Limit
        };

        string term = (request.Term ?? string.Empty).Trim();
        if (term.Length > 100)
        {
            term = term[..100];
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string sql =
            """
            SELECT TOP (@Limit)
                sc.[Id],
                sc.[Name]
            FROM [customers].StoreCategories AS sc
            WHERE
                @Search = N''
                OR LOWER(sc.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
            ORDER BY
                CASE WHEN LOWER(sc.[Name]) LIKE LOWER(@Search) + N'%' THEN 0 ELSE 1 END,
                sc.[SortOrder] ASC,
                sc.[Name] ASC,
                sc.[Id] ASC;
            """;

        List<SearchStoreCategoryResponse> items = (await connection.QueryAsync<SearchStoreCategoryResponse>(
            new CommandDefinition(sql, new { Search = term, Limit = limit }, cancellationToken: cancellationToken)))
            .AsList();

        return items;
    }
}
