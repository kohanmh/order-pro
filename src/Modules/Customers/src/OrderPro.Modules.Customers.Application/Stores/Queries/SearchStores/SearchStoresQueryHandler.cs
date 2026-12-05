using OrderPro.Modules.Customers.Domain.Stores;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.SearchStores;

internal sealed class SearchStoresQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<SearchStoresQuery, SearchStoresResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchStoresResponse>> Handle(
        SearchStoresQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = StoreSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchStoresResponse>(StoreErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;
        Guid? customerId = request.CustomerId is Guid id && id != Guid.Empty ? id : null;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                s.[Id],
                s.[Name],
                s.[CreatedAt]
            FROM [customers].Stores AS s
            INNER JOIN [customers].Customers AS c ON c.[Id] = s.[CustomerId]
            WHERE s.[IsActive] = 1
              AND c.[IsDeleted] = 0
              AND (@CustomerId IS NULL OR s.[CustomerId] = @CustomerId)
              AND (@Search IS NULL OR LOWER(s.[Name]) LIKE N'%' + LOWER(@Search) + N'%')
              AND (
                    @CreatedAt IS NULL
                    OR s.[CreatedAt] < @CreatedAt
                    OR (
                        s.[CreatedAt] = @CreatedAt
                        AND s.[Id] < @Id
                    )
                  )
            ORDER BY
                s.[CreatedAt] DESC,
                s.[Id] DESC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;

        List<StoreRow> items = (await connection.QueryAsync<StoreRow>(
            new CommandDefinition(
                sql,
                new
                {
                    CustomerId = customerId,
                    Search = search,
                    CreatedAt = request.All ? null : cursor?.CreatedAt,
                    Id = request.All ? null : cursor?.Id,
                    Take = request.All ? MaxLimit : limit + 1
                },
                cancellationToken: cancellationToken)))
            .AsList();

        if (request.All)
        {
            return new SearchStoresResponse(items.Select(Map).ToList(), null, false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        StoreRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new StoreSearchCursor(last.CreatedAt, last.Id).Encode()
            : null;

        return new SearchStoresResponse(items.Select(Map).ToList(), nextCursor, hasNextPage);
    }

    private static SearchStoreResponse Map(StoreRow row) => new(row.Id, row.Name);

    private sealed record StoreRow(Guid Id, string Name, DateTime CreatedAt);
}
