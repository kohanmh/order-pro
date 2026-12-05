using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Identity;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.SearchVisitors;

internal sealed class SearchVisitorsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users)
    : IQueryHandler<SearchVisitorsQuery, SearchVisitorsResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchVisitorsResponse>> Handle(
        SearchVisitorsQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = VisitorSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchVisitorsResponse>(FieldSalesErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                p.[Id],
                p.[UserId],
                p.[Code],
                p.[CreatedAtUtc]
            FROM [fieldsales].VisitorProfiles AS p
            WHERE p.[IsActive] = 1
              AND (@SalesLineId IS NULL OR p.[SalesLineId] = @SalesLineId)
              AND (
                    @Search IS NULL
                    OR LOWER(p.[Code]) LIKE N'%' + LOWER(@Search) + N'%'
                  )
              AND (
                    @CreatedAtUtc IS NULL
                    OR p.[CreatedAtUtc] < @CreatedAtUtc
                    OR (
                        p.[CreatedAtUtc] = @CreatedAtUtc
                        AND p.[Id] < @Id
                    )
                  )
            ORDER BY
                p.[CreatedAtUtc] DESC,
                p.[Id] DESC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;

        List<VisitorRow> items = (await connection.QueryAsync<VisitorRow>(
            new CommandDefinition(
                sql,
                new
                {
                    Search = search,
                    request.SalesLineId,
                    CreatedAtUtc = request.All ? null : cursor?.CreatedAtUtc,
                    Id = request.All ? null : cursor?.Id,
                    Take = request.All ? MaxLimit : limit + 1
                },
                cancellationToken: cancellationToken)))
            .AsList();

        Guid[] userIds = [.. items.Select(row => row.UserId).Distinct()];
        IReadOnlyDictionary<Guid, string> userNames = await users.GetUserNamesAsync(
            userIds,
            request.AccessToken,
            cancellationToken);

        if (request.All)
        {
            return new SearchVisitorsResponse(items.Select(row => Map(row, userNames)).ToList(), null, false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        VisitorRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new VisitorSearchCursor(last.CreatedAtUtc, last.Id).Encode()
            : null;

        return new SearchVisitorsResponse(items.Select(row => Map(row, userNames)).ToList(), nextCursor, hasNextPage);
    }

    private static SearchVisitorResponse Map(
        VisitorRow row,
        IReadOnlyDictionary<Guid, string> userNames)
    {
        if (userNames.TryGetValue(row.UserId, out string? name) && !string.IsNullOrWhiteSpace(name))
        {
            return new SearchVisitorResponse(row.Id, name.Trim());
        }

        return new SearchVisitorResponse(row.Id, row.Code);
    }

    private sealed record VisitorRow(Guid Id, Guid UserId, string Code, DateTime CreatedAtUtc);
}
