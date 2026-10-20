using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain.Methods;

namespace OrderPro.Modules.Ordering.Application.Methods.Queries.SearchPaymentMethods;

internal sealed class SearchPaymentMethodsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<SearchPaymentMethodsQuery, SearchPaymentMethodsResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchPaymentMethodsResponse>> Handle(
        SearchPaymentMethodsQuery request,
        CancellationToken cancellationToken)
    {
        int limit = request.Limit <= 0
            ? DefaultLimit
            : Math.Min(request.Limit, MaxLimit);

        var cursor = PaymentMethodSearchCursor.Decode(request.Cursor);
        if (!request.All && !string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchPaymentMethodsResponse>(MethodErrors.InvalidCursor);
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
            FROM [ordering].PaymentMethods AS m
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

        List<PaymentMethodRow> items = (await connection.QueryAsync<PaymentMethodRow>(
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
            return new SearchPaymentMethodsResponse(
                items.Select(row => new SearchPaymentMethodResponse(row.Id, row.Name)).ToArray(),
                null,
                false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        PaymentMethodRow? last = items.Count == 0 ? null : items[^1];
        string? nextCursor = hasNextPage && last is not null
            ? new PaymentMethodSearchCursor(last.Name, last.Id).Encode()
            : null;

        return new SearchPaymentMethodsResponse(
            items.Select(row => new SearchPaymentMethodResponse(row.Id, row.Name)).ToArray(),
            nextCursor,
            hasNextPage);
    }

    private sealed record PaymentMethodRow(Guid Id, string Name);
}
