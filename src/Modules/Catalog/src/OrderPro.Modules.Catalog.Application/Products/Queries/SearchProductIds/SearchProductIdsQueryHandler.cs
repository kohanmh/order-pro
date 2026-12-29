using System.Data.Common;
using OrderPro.Modules.Catalog.Domain.Search;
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
        (_, _, string rawTerm) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (rawTerm.Length == 0)
        {
            return Array.Empty<Guid>();
        }

        string term = ProductSearchSynonyms.Rewrite(rawTerm);
        if (term.Length == 0)
        {
            term = rawTerm;
        }

        string normalized = PersianSearchNormalizer.NormalizeCollapsed(term);
        string rawNormalized = PersianSearchNormalizer.NormalizeCollapsed(rawTerm);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT TOP (200) p.[Id]
            FROM [catalog].Products AS p
            WHERE
                (@IncludeInactive = 1 OR p.[IsActive] = 1)
                AND (
                    p.Name LIKE '%' + @Search + '%'
                    OR p.Slug LIKE '%' + @Search + '%'
                    OR p.Sku = @Search
                    OR p.Sku = @RawSearch
                    OR LOWER(p.Sku) LIKE N'%' + LOWER(@Search) + N'%'
                    OR p.Barcode = @Search
                    OR p.Barcode = @RawSearch
                    OR p.SearchName LIKE '%' + @Search + '%'
                    OR (@Normalized <> '' AND p.SearchName LIKE '%' + @Normalized + '%')
                    OR (@RawNormalized <> '' AND p.SearchName LIKE '%' + @RawNormalized + '%')
                )
            ORDER BY p.Name ASC;
            """;

        List<Guid> ids = (await connection.QueryAsync<Guid>(
            new CommandDefinition(
                sql,
                new
                {
                    Search = term,
                    RawSearch = rawTerm,
                    Normalized = normalized,
                    RawNormalized = rawNormalized,
                    IncludeInactive = request.IncludeInactive ? 1 : 0
                },
                cancellationToken: cancellationToken))).AsList();

        return ids;
    }
}
