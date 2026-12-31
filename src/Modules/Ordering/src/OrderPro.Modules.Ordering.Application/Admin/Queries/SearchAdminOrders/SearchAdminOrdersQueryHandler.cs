using OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.SearchAdminOrders;

internal sealed class SearchAdminOrdersQueryHandler(IAdminQueryRepository repository)
    : IQueryHandler<SearchAdminOrdersQuery, SearchAdminOrdersResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchAdminOrdersResponse>> Handle(
        SearchAdminOrdersQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = OrderSearchCursor.Decode(request.Cursor);
        if (!request.All && !string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchAdminOrdersResponse>(OrderErrors.InvalidCursor);
        }

        Result<int?> status = ParseStatus(request.Status);
        if (status.IsFailure)
        {
            return Result.Failure<SearchAdminOrdersResponse>(status.Error);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;

        Guid? vendorBranchId = request.VendorBranchId is Guid branchId && branchId != Guid.Empty
            ? branchId
            : null;

        DateTime? createdAtUtc = request.All ? null : cursor?.CreatedAtUtc;
        Guid? id = request.All ? null : cursor?.Id;

        var items = (await repository.SearchAdminOrdersAsync(search, status.Value, vendorBranchId, createdAtUtc, id, request.All ? MaxLimit : limit + 1, cancellationToken)).ToList();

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

    private static Result<int?> ParseStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return Result.Success<int?>(null);
        }

        return OrderStatusParser.TryParse(status, out OrderStatus parsed)
            ? (int)parsed
            : Result.Failure<int?>(OrderErrors.InvalidSearchStatus);
    }

    internal sealed record OrderRow(
        Guid Id,
        string CustomerNameSnapshot,
        string StoreNameSnapshot,
        DateTime CreatedAtUtc);
}
