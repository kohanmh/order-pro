using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Domain.Search;

namespace OrderPro.Modules.Catalog.Application.Brands.Queries.SearchBrands;

internal sealed class SearchBrandsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<SearchBrandsQuery, IReadOnlyList<SearchBrandResponse>>
{
    private const int MaxLimit = 50;
    private const int DefaultLimit = 20;

    public async Task<Result<IReadOnlyList<SearchBrandResponse>>> Handle(
        SearchBrandsQuery request,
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
                b.[Id],
                b.[Name]
            FROM [catalog].Brands AS b
            WHERE b.[IsActive] = 1
              AND (
                    @Search = N''
                    OR LOWER(b.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(b.[Slug]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(b.[LatinName]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@Normalized <> N'' AND b.[SearchName] LIKE N'%' + @Normalized + N'%')
                  )
            ORDER BY
                CASE
                    WHEN LOWER(b.[Name]) LIKE LOWER(@Search) + N'%' THEN 0
                    WHEN LOWER(b.[LatinName]) LIKE LOWER(@Search) + N'%' THEN 0
                    WHEN LOWER(b.[Slug]) LIKE LOWER(@Search) + N'%' THEN 0
                    ELSE 1
                END,
                b.[Priority] ASC,
                b.[Name] ASC,
                b.[Id] ASC;
            """;

        List<SearchBrandResponse> items = (await connection.QueryAsync<SearchBrandResponse>(
            new CommandDefinition(
                sql,
                new { Search = term, Normalized = normalized, Limit = limit },
                cancellationToken: cancellationToken)))
            .AsList();

        return items;
    }
}
