using OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Orders.GetAdminOrders;

internal sealed class GetAdminOrdersQueryHandler(IAdminQueryRepository repository)
    : IQueryHandler<GetAdminOrdersQuery, PaginatedResult<AdminOrderListItemResponse>>
{
    public async Task<Result<PaginatedResult<AdminOrderListItemResponse>>> Handle(
        GetAdminOrdersQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        (int page, int pageSize, string normalizedSearch) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.Search);
        int[] statuses = ParseStatuses(request.Status);
        Guid[] paymentMethodIds = ParseGuids(request.PaymentMethodId);
        Guid[] deliveryMethodIds = ParseGuids(request.DeliveryMethodId);

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;

        (int totalCount, IReadOnlyList<AdminOrderListRow> rows) = await repository.GetAdminOrdersAsync(request, search, statuses, paymentMethodIds, deliveryMethodIds, page, pageSize, cancellationToken);

        List<AdminOrderListItemResponse> items =
        [
            .. rows.Select(row => new AdminOrderListItemResponse(
                row.Id,
                row.CustomerId,
                row.UserId,
                row.Customer,
                row.Store,
                OrderStatusParser.ToWire(row.Status),
                row.SubtotalMinorUnits,
                row.DiscountMinorUnits,
                row.TaxMinorUnits,
                row.TotalMinorUnits,
                row.Currency,
                row.CreatedAtUtc))
        ];
        return new PaginatedResult<AdminOrderListItemResponse>(items, page, pageSize, totalCount);
    }

    private static int[] ParseStatuses(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return [];
        }

        var statuses = new List<int>();
        foreach (string token in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (OrderStatusParser.TryParse(token, out OrderStatus parsed))
            {
                statuses.Add((int)parsed);
            }
        }

        return [.. statuses.Distinct()];
    }

    private static Guid[] ParseGuids(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return [];
        }

        var ids = new List<Guid>();
        foreach (string token in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Guid.TryParse(token, out Guid id) && id != Guid.Empty)
            {
                ids.Add(id);
            }
        }

        return [.. ids.Distinct()];
    }

    internal sealed record AdminOrderListRow(
        Guid Id,
        Guid CustomerId,
        Guid UserId,
        string Customer,
        string Store,
        int Status,
        long SubtotalMinorUnits,
        long DiscountMinorUnits,
        long TaxMinorUnits,
        long TotalMinorUnits,
        string Currency,
        DateTime CreatedAtUtc);
}
