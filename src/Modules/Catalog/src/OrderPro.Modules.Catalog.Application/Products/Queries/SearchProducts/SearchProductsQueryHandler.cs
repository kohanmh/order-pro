using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Domain.Search;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.SearchProducts;

internal sealed class SearchProductsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<SearchProductsQuery, IReadOnlyList<SearchProductResponse>>
{
    private const int MaxLimit = 50;
    private const int DefaultLimit = 20;

    public async Task<Result<IReadOnlyList<SearchProductResponse>>> Handle(
        SearchProductsQuery request,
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

        string normalized = PersianSearchNormalizer.NormalizeCollapsed(term);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string sql =
            """
            SELECT TOP (@Limit)
                p.[Id],
                p.[Name]
            FROM [catalog].Products AS p
            WHERE p.[IsActive] = 1
              AND (
                    @Search = N''
                    OR LOWER(p.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(p.[Sku]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(p.[Barcode]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@Normalized <> N'' AND p.[SearchName] LIKE N'%' + @Normalized + N'%')
                  )
            ORDER BY
                CASE
                    WHEN LOWER(p.[Name]) LIKE LOWER(@Search) + N'%' THEN 0
                    WHEN LOWER(p.[Sku]) LIKE LOWER(@Search) + N'%' THEN 0
                    ELSE 1
                END,
                p.[Name] ASC,
                p.[Id] ASC;
            """;

        List<SearchProductResponse> items = (await connection.QueryAsync<SearchProductResponse>(
            new CommandDefinition(
                sql,
                new { Search = term, Normalized = normalized, Limit = limit },
                cancellationToken: cancellationToken)))
            .AsList();

        return items;
    }
}
