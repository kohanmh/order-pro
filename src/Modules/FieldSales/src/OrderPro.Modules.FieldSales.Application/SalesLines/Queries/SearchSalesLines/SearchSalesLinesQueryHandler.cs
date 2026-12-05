using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.FieldSales.Application.SalesLines.Queries.SearchSalesLines;

internal sealed class SearchSalesLinesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<SearchSalesLinesQuery, SearchSalesLinesResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchSalesLinesResponse>> Handle(
        SearchSalesLinesQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = SalesLineSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchSalesLinesResponse>(FieldSalesErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                l.[Id],
                l.[Name],
                l.[CreatedAtUtc]
            FROM [fieldsales].SalesLines AS l
            WHERE l.[IsActive] = 1
              AND (
                    @Search IS NULL
                    OR LOWER(l.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(l.[Code]) LIKE N'%' + LOWER(@Search) + N'%'
                  )
              AND (
                    @CreatedAtUtc IS NULL
                    OR l.[CreatedAtUtc] < @CreatedAtUtc
                    OR (
                        l.[CreatedAtUtc] = @CreatedAtUtc
                        AND l.[Id] < @Id
                    )
                  )
            ORDER BY
                l.[CreatedAtUtc] DESC,
                l.[Id] DESC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;

        List<SalesLineRow> items = (await connection.QueryAsync<SalesLineRow>(
            new CommandDefinition(
                sql,
                new
                {
                    Search = search,
                    CreatedAtUtc = request.All ? null : cursor?.CreatedAtUtc,
                    Id = request.All ? null : cursor?.Id,
                    Take = request.All ? MaxLimit : limit + 1
                },
                cancellationToken: cancellationToken)))
            .AsList();

        if (request.All)
        {
            return new SearchSalesLinesResponse(items.Select(Map).ToList(), null, false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        SalesLineRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new SalesLineSearchCursor(last.CreatedAtUtc, last.Id).Encode()
            : null;

        return new SearchSalesLinesResponse(items.Select(Map).ToList(), nextCursor, hasNextPage);
    }

    private static SearchSalesLineResponse Map(SalesLineRow row) => new(row.Id, row.Name);

    private sealed record SalesLineRow(Guid Id, string Name, DateTime CreatedAtUtc);
}
