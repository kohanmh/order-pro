using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain.Orders;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.SearchAdminOrders;

internal sealed class SearchAdminOrdersQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<SearchAdminOrdersQuery, SearchAdminOrdersResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchAdminOrdersResponse>> Handle(
        SearchAdminOrdersQuery request,
        CancellationToken cancellationToken)
    {
        int limit = request.Limit <= 0
            ? DefaultLimit
            : Math.Min(request.Limit, MaxLimit);

        var cursor = OrderSearchCursor.Decode(request.Cursor);
        if (!request.All && !string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchAdminOrdersResponse>(OrderErrors.InvalidCursor);
        }

        Result<string?> status = ParseStatus(request.Status);
        if (status.IsFailure)
        {
            return Result.Failure<SearchAdminOrdersResponse>(status.Error);
        }

        string? search = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim();
        if (search is { Length: > 100 })
        {
            search = search[..100];
        }

        Guid? vendorBranchId = request.VendorBranchId is Guid branchId && branchId != Guid.Empty
            ? branchId
            : null;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                o.[Id],
                o.[CustomerNameSnapshot],
                o.[StoreNameSnapshot],
                o.[CreatedAtUtc]
            FROM [ordering].Orders AS o
            WHERE
                (
                    @Search IS NULL
                    OR LOWER(o.[CustomerNameSnapshot]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(o.[StoreNameSnapshot]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(o.[RecipientNameSnapshot]) LIKE N'%' + LOWER(@Search) + N'%'
                )
                AND (@Status IS NULL OR o.[Status] = @Status)
                AND (
                    @VendorBranchId IS NULL
                    OR EXISTS (
                        SELECT 1
                        FROM [ordering].VendorOrders AS v
                        WHERE v.OrderId = o.Id
                          AND v.VendorBranchId = @VendorBranchId
                    )
                )
                AND (
                    @CreatedAtUtc IS NULL
                    OR o.[CreatedAtUtc] < @CreatedAtUtc
                    OR (
                        o.[CreatedAtUtc] = @CreatedAtUtc
                        AND o.[Id] < @Id
                    )
                )
            ORDER BY
                o.[CreatedAtUtc] DESC,
                o.[Id] DESC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;

        DateTime? createdAtUtc = request.All ? null : cursor?.CreatedAtUtc;
        Guid? id = request.All ? null : cursor?.Id;

        List<OrderRow> items = (await connection.QueryAsync<OrderRow>(
            new CommandDefinition(
                sql,
                new
                {
                    Search = search,
                    Status = status.Value,
                    VendorBranchId = vendorBranchId,
                    CreatedAtUtc = createdAtUtc,
                    Id = id,
                    Take = request.All ? MaxLimit : limit + 1
                },
                cancellationToken: cancellationToken)))
            .AsList();

        if (request.All)
        {
            return new SearchAdminOrdersResponse(items.Select(Map).ToList(), null, false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        OrderRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new OrderSearchCursor(last.CreatedAtUtc, last.Id).Encode()
            : null;

        return new SearchAdminOrdersResponse(items.Select(Map).ToList(), nextCursor, hasNextPage);
    }

    private static SearchAdminOrderResponse Map(OrderRow row)
    {
        string name = string.Join(
            " — ",
            new[] { row.CustomerNameSnapshot, row.StoreNameSnapshot }
                .Where(value => !string.IsNullOrWhiteSpace(value)));
        if (name.Length == 0)
        {
            name = row.Id.ToString();
        }

        return new SearchAdminOrderResponse(row.Id, name);
    }

    private static Result<string?> ParseStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return Result.Success<string?>(null);
        }

        return OrderStatusParser.TryParse(status, out OrderStatus parsed)
            ? parsed.ToString()
            : Result.Failure<string?>(OrderErrors.InvalidSearchStatus);
    }

    private sealed record OrderRow(
        Guid Id,
        string CustomerNameSnapshot,
        string StoreNameSnapshot,
        DateTime CreatedAtUtc);
}
