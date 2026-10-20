using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain.Methods;

namespace OrderPro.Modules.Ordering.Application.Methods.Queries.SearchDeliveryMethods;

internal sealed class SearchDeliveryMethodsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<SearchDeliveryMethodsQuery, SearchDeliveryMethodsResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchDeliveryMethodsResponse>> Handle(
        SearchDeliveryMethodsQuery request,
        CancellationToken cancellationToken)
    {
        int limit = request.Limit <= 0
            ? DefaultLimit
            : Math.Min(request.Limit, MaxLimit);

        var cursor = DeliveryMethodSearchCursor.Decode(request.Cursor);
        if (!request.All && !string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchDeliveryMethodsResponse>(MethodErrors.InvalidCursor);
        }

        string? search = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim();
        if (search is { Length: > 100 })
        {
            search = search[..100];
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                m.Id,
                m.Name
            FROM [ordering].DeliveryMethods AS m
            WHERE (@Active IS NULL OR m.IsActive = @Active)
              AND (@Search IS NULL OR m.Name LIKE N'%' + @Search + N'%')
              AND (
                    @Name IS NULL
                    OR m.Name > @Name
                    OR (m.Name = @Name AND m.Id > @Id)
                  )
            ORDER BY m.Name, m.Id
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;

        List<DeliveryMethodRow> items = (await connection.QueryAsync<DeliveryMethodRow>(
            new CommandDefinition(
                sql,
                new
                {
                    Search = search,
                    request.Active,
                    Name = request.All ? null : cursor?.Name,
                    Id = request.All ? null : cursor?.Id,
                    Take = request.All ? MaxLimit : limit + 1
                },
                cancellationToken: cancellationToken))).AsList();

        if (request.All)
        {
            return new SearchDeliveryMethodsResponse(
                items.Select(row => new SearchDeliveryMethodResponse(row.Id, row.Name)).ToArray(),
                null,
                false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        DeliveryMethodRow? last = items.Count == 0 ? null : items[^1];
        string? nextCursor = hasNextPage && last is not null
            ? new DeliveryMethodSearchCursor(last.Name, last.Id).Encode()
            : null;

        return new SearchDeliveryMethodsResponse(
            items.Select(row => new SearchDeliveryMethodResponse(row.Id, row.Name)).ToArray(),
            nextCursor,
            hasNextPage);
    }

    private sealed record DeliveryMethodRow(Guid Id, string Name);
}
