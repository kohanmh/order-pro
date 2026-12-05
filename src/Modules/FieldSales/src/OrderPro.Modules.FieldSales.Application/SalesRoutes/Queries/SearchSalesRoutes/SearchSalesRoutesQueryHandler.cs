using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.SearchSalesRoutes;

internal sealed class SearchSalesRoutesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<SearchSalesRoutesQuery, SearchSalesRoutesResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchSalesRoutesResponse>> Handle(
        SearchSalesRoutesQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = SalesRouteSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchSalesRoutesResponse>(FieldSalesErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                r.[Id],
                r.[Name],
                r.[CreatedAtUtc]
            FROM [fieldsales].SalesRoutes AS r
            WHERE r.[IsActive] = 1
              AND (
                    @Search IS NULL
                    OR LOWER(r.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(r.[Code]) LIKE N'%' + LOWER(@Search) + N'%'
                  )
              AND (
                    @CreatedAtUtc IS NULL
                    OR r.[CreatedAtUtc] < @CreatedAtUtc
                    OR (
                        r.[CreatedAtUtc] = @CreatedAtUtc
                        AND r.[Id] < @Id
                    )
                  )
            ORDER BY
                r.[CreatedAtUtc] DESC,
                r.[Id] DESC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;

        List<RouteRow> items = (await connection.QueryAsync<RouteRow>(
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
            return new SearchSalesRoutesResponse(items.Select(Map).ToList(), null, false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        RouteRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new SalesRouteSearchCursor(last.CreatedAtUtc, last.Id).Encode()
            : null;

        return new SearchSalesRoutesResponse(items.Select(Map).ToList(), nextCursor, hasNextPage);
    }

    private static SearchSalesRouteResponse Map(RouteRow row) => new(row.Id, row.Name);

    private sealed record RouteRow(Guid Id, string Name, DateTime CreatedAtUtc);
}
