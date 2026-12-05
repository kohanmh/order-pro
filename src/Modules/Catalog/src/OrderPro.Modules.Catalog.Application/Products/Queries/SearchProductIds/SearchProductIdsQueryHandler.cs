using OrderPro.Modules.Catalog.Domain.Search;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.SearchProductIds;

internal sealed class SearchProductIdsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<SearchProductIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        SearchProductIdsQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length == 0)
        {
            return Array.Empty<Guid>();
        }

        string normalized = PersianSearchNormalizer.NormalizeCollapsed(term);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT TOP (200) p.[Id]
            FROM [catalog].Products AS p
            WHERE
                p.Name LIKE '%' + @Search + '%'
                OR p.Slug LIKE '%' + @Search + '%'
                OR p.Sku = @Search
                OR LOWER(p.Sku) LIKE N'%' + LOWER(@Search) + N'%'
                OR p.Barcode = @Search
                OR p.SearchName LIKE '%' + @Search + '%'
                OR (@Normalized <> '' AND p.SearchName LIKE '%' + @Normalized + '%')
            ORDER BY p.Name ASC;
            """;

        List<Guid> ids = (await connection.QueryAsync<Guid>(
            new CommandDefinition(
                sql,
                new { Search = term, Normalized = normalized },
                cancellationToken: cancellationToken))).AsList();

        return ids;
    }
}
