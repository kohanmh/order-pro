using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Orders;
using System.Data;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Admin.Queries.SearchAdminOrders;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrders;

internal sealed class GetOrdersQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerRuleClient customerRules)
    : IQueryHandler<GetOrdersQuery, GetOrdersPageResponse>
{
    private const int DefaultLimit = 20;
    private static readonly int[] EmptyStatuses = [-1];

    public async Task<Result<GetOrdersPageResponse>> Handle(GetOrdersQuery request, CancellationToken cancellationToken)
    {
        if (request.ActorUserId == Guid.Empty)
        {
            return Result.Failure<GetOrdersPageResponse>(OrderingErrors.ActorRequired);
        }

        if (!request.CustomerId.HasValue || request.CustomerId == Guid.Empty)
        {
            return Result.Failure<GetOrdersPageResponse>(OrderErrors.CustomerRequired);
        }

        if (!request.StoreId.HasValue || request.StoreId == Guid.Empty)
        {
            return Result.Failure<GetOrdersPageResponse>(OrderErrors.StoreRequired);
        }

        Result<CustomerDiscountFacts> audience = await customerRules.GetAsync(
            request.CustomerId.Value,
            request.StoreId.Value,
            request.BearerToken,
            cancellationToken);
        if (audience.IsFailure)
        {
            return Result.Failure<GetOrdersPageResponse>(audience.Error);
        }

        cancellationToken.ThrowIfCancellationRequested();

        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = OrderSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<GetOrdersPageResponse>(OrderErrors.InvalidCursor);
        }

        Result<int[]> statuses = ParseStatuses(request.Status);
        if (statuses.IsFailure)
        {
            return Result.Failure<GetOrdersPageResponse>(statuses.Error);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT TOP (@Take)
                o.Id,
                o.Status,
                o.CreatedAtUtc,
                o.TotalMinorUnits AS TotalAmount,
                o.VendorNameSnapshot AS Vendor
            FROM [ordering].Orders AS o
            WHERE (@FilterByCreator = 0 OR (
                    o.CreatedByUserId = @ActorUserId
                    OR (
                        o.CreatedByUserId IS NULL
                        AND (o.UserId = @ActorUserId OR o.UserId = @SessionActorUserId)
                    )
                  ))
              AND o.CustomerId = @CustomerId
              AND o.StoreId = @StoreId
              AND (@HasStatuses = 0 OR o.Status IN @Statuses)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), o.Id) LIKE N'%' + @Search + N'%'
                    OR o.StoreNameSnapshot LIKE N'%' + @Search + N'%'
                    OR o.VendorNameSnapshot LIKE N'%' + @Search + N'%'
                    OR o.CustomerNameSnapshot LIKE N'%' + @Search + N'%'
                    OR (
                        N'ORD-' + CONVERT(char(8), o.CreatedAtUtc, 112) + N'-'
                        + UPPER(LEFT(REPLACE(CONVERT(nvarchar(36), o.Id), N'-', N''), 8))
                    ) LIKE N'%' + @Search + N'%'
                  )
              AND (
                    @CreatedAtUtc IS NULL
                    OR o.CreatedAtUtc < @CreatedAtUtc
                    OR (
                        o.CreatedAtUtc = @CreatedAtUtc
                        AND o.Id < @Id
                    )
                  )
            ORDER BY o.CreatedAtUtc DESC, o.Id DESC;
            """;

        int[] statusValues = statuses.Value;
        var parameters = new DynamicParameters();
        parameters.Add("ActorUserId", request.ActorUserId);
        parameters.Add("SessionActorUserId", request.SessionActorUserId);
        parameters.Add("CustomerId", request.CustomerId);
        parameters.Add("StoreId", request.StoreId);
        parameters.Add("FilterByCreator", request.FilterByCreator ? 1 : 0);
        parameters.Add("HasStatuses", statusValues.Length > 0 ? 1 : 0);
        parameters.Add("Statuses", statusValues.Length > 0 ? statusValues : EmptyStatuses);
        parameters.Add("Search", search);
        parameters.Add("CreatedAtUtc", cursor?.CreatedAtUtc);
        parameters.Add("Id", cursor?.Id);
        parameters.Add("Take", limit + 1, DbType.Int32);

        List<OrderListRow> orders = (await connection.QueryAsync<OrderListRow>(
            new CommandDefinition(sql, parameters, cancellationToken: cancellationToken))).AsList();

        IReadOnlyList<OrderStatusCountResponse> statusCounts =
            await ReadStatusCountsAsync(connection, request, search, cancellationToken);

        bool hasNextPage = orders.Count > limit;

        if (orders.Count > limit)
        {
            orders.RemoveRange(limit, orders.Count - limit);
        }

        if (orders.Count == 0)
        {
            return new GetOrdersPageResponse([], null, false, statusCounts);
        }

        OrderListItemResponse[] items =
        [
            .. orders.Select(order => new OrderListItemResponse(
                order.Id,
                OrderStatusDisplay.ToEn(order.Status),
                OrderStatusDisplay.ToFa(order.Status),
                order.CreatedAtUtc,
                order.TotalAmount,
                order.Vendor ?? string.Empty))
        ];

        OrderListRow last = orders[^1];
        string? nextCursor = hasNextPage
            ? new OrderSearchCursor(last.CreatedAtUtc, last.Id).Encode()
            : null;

        return new GetOrdersPageResponse(items, nextCursor, hasNextPage, statusCounts);
    }

    private static async Task<IReadOnlyList<OrderStatusCountResponse>> ReadStatusCountsAsync(
        DbConnection connection,
        GetOrdersQuery request,
        string? search,
        CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                o.Status,
                COUNT(*) AS Total
            FROM [ordering].Orders AS o
            WHERE (@FilterByCreator = 0 OR (
                    o.CreatedByUserId = @ActorUserId
                    OR (
                        o.CreatedByUserId IS NULL
                        AND (o.UserId = @ActorUserId OR o.UserId = @SessionActorUserId)
                    )
                  ))
              AND o.CustomerId = @CustomerId
              AND o.StoreId = @StoreId
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), o.Id) LIKE N'%' + @Search + N'%'
                    OR o.StoreNameSnapshot LIKE N'%' + @Search + N'%'
                    OR o.VendorNameSnapshot LIKE N'%' + @Search + N'%'
                    OR o.CustomerNameSnapshot LIKE N'%' + @Search + N'%'
                    OR (
                        N'ORD-' + CONVERT(char(8), o.CreatedAtUtc, 112) + N'-'
                        + UPPER(LEFT(REPLACE(CONVERT(nvarchar(36), o.Id), N'-', N''), 8))
                    ) LIKE N'%' + @Search + N'%'
                  )
            GROUP BY o.Status;
            """;

        List<StatusCountRow> rows = (await connection.QueryAsync<StatusCountRow>(
            new CommandDefinition(
                sql,
                new
                {
                    request.ActorUserId,
                    request.SessionActorUserId,
                    request.CustomerId,
                    request.StoreId,
                    FilterByCreator = request.FilterByCreator ? 1 : 0,
                    Search = search
                },
                cancellationToken: cancellationToken))).AsList();

        return rows
            .Select(row => new OrderStatusCountResponse(
                OrderStatusDisplay.ToEn(row.Status),
                row.Total,
                OrderStatusDisplay.ToFa(row.Status)))
            .ToArray();
    }

    private sealed record OrderListRow(
        Guid Id,
        int Status,
        DateTime CreatedAtUtc,
        long TotalAmount,
        string? Vendor);

    private sealed record StatusCountRow(int Status, int Total);

    private static Result<int[]> ParseStatuses(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) ||
            raw.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            return Array.Empty<int>();
        }

        var statuses = new HashSet<int>();
        foreach (string token in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (token.Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!OrderStatusParser.TryParse(token, out OrderStatus parsed))
            {
                return Result.Failure<int[]>(OrderErrors.InvalidSearchStatus);
            }

            statuses.Add((int)parsed);
            if (parsed == OrderStatus.Pending)
            {
                statuses.Add((int)OrderStatus.Draft);
            }
        }

        return statuses.Count == 0
            ? Result.Failure<int[]>(OrderErrors.InvalidSearchStatus)
            : Result.Success<int[]>([.. statuses]);
    }
}
