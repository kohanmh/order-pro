using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Domain.Warehouses;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Queries.SearchWarehouses;

internal sealed class SearchWarehousesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<SearchWarehousesQuery, SearchWarehousesResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchWarehousesResponse>> Handle(
        SearchWarehousesQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = WarehouseSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchWarehousesResponse>(WarehouseErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                w.[Id],
                w.[Name]
            FROM [inventory].Warehouses AS w
            WHERE w.[IsActive] = 1
              AND (
                    @Search IS NULL
                    OR LOWER(w.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(w.[Code]) LIKE N'%' + LOWER(@Search) + N'%'
                  )
              AND (
                    @CursorName IS NULL
                    OR w.[Name] > @CursorName
                    OR (
                        w.[Name] = @CursorName
                        AND w.[Id] > @CursorId
                    )
                  )
            ORDER BY
                w.[Name] ASC,
                w.[Id] ASC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;

        List<WarehouseRow> items = (await connection.QueryAsync<WarehouseRow>(
            new CommandDefinition(
                sql,
                new
                {
                    Search = search,
                    CursorName = request.All ? null : cursor?.Name,
                    CursorId = request.All ? (Guid?)null : cursor?.Id,
                    Take = request.All ? MaxLimit : limit + 1
                },
                cancellationToken: cancellationToken)))
            .AsList();

        if (request.All)
        {
            return new SearchWarehousesResponse(items.Select(Map).ToList(), null, false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        WarehouseRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new WarehouseSearchCursor(last.Name, last.Id).Encode()
            : null;

        return new SearchWarehousesResponse(items.Select(Map).ToList(), nextCursor, hasNextPage);
    }

    private static SearchWarehouseResponse Map(WarehouseRow row) => new(row.Id, row.Name);

    private sealed record WarehouseRow(Guid Id, string Name);
}
