using OrderPro.Modules.Ordering.Application.Orders.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain.Orders;

using OrderPro.Modules.Ordering.Application.Admin.Queries.SearchAdminOrders;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrders;

internal sealed class GetOrdersQueryHandler(
    IOrdersQueryRepository repository,
    ICustomerStoreAccessApi customers)
    : IQueryHandler<GetOrdersQuery, GetOrdersPageResponse>
{
    private const int DefaultLimit = 20;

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

        if (!await customers.CanAccessStoreOrderHistoryAsync(
                request.ActorUserId, request.CustomerId.Value, request.StoreId.Value, cancellationToken))
        {
            return Result.Failure<GetOrdersPageResponse>(OrderingErrors.CustomerFactsFailed);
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

        var orders = (await repository.GetOrdersPageAsync(request, statuses.Value, search, cursor, limit + 1, cancellationToken)).ToList();

        IReadOnlyList<OrderStatusCountResponse> statusCounts =
            await ReadStatusCountsAsync(request, search, cancellationToken);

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

    private async Task<IReadOnlyList<OrderStatusCountResponse>> ReadStatusCountsAsync(
        GetOrdersQuery request,
        string? search,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<StatusCountRow> rows = await repository.GetOrderStatusCountsAsync(request, search, cancellationToken);

        return rows
            .Select(row => new OrderStatusCountResponse(
                OrderStatusDisplay.ToEn(row.Status),
                row.Total,
                OrderStatusDisplay.ToFa(row.Status)))
            .ToArray();
    }

    internal sealed record OrderListRow(
        Guid Id,
        int Status,
        DateTime CreatedAtUtc,
        long TotalAmount,
        string? Vendor);

    internal sealed record StatusCountRow(int Status, int Total);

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
