using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Orders.GetAdminOrders;

internal sealed class GetAdminOrdersQueryHandler(IDbConnectionFactory dbConnectionFactory)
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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            """
            FROM [ordering].Orders AS o
            WHERE (@CustomerId IS NULL OR o.CustomerId = @CustomerId)
              AND (@HasStatuses = 0 OR o.Status IN @Statuses)
              AND (@FromUtc IS NULL OR o.CreatedAtUtc >= @FromUtc)
              AND (@ToUtc IS NULL OR o.CreatedAtUtc <= @ToUtc)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), o.Id) LIKE N'%' + @Search + N'%'
                    OR o.CustomerNameSnapshot LIKE N'%' + @Search + N'%'
                    OR o.CustomerNationalCodeSnapshot LIKE N'%' + @Search + N'%'
                    OR o.StoreNameSnapshot LIKE N'%' + @Search + N'%'
                    OR o.VendorNameSnapshot LIKE N'%' + @Search + N'%'
                    OR (
                        N'ORD-' + CONVERT(char(8), o.CreatedAtUtc, 112) + N'-'
                        + UPPER(LEFT(REPLACE(CONVERT(nvarchar(36), o.Id), N'-', N''), 8))
                    ) LIKE N'%' + @Search + N'%'
                  )
              AND (
                    @HasPaymentMethodIds = 0
                    OR EXISTS (
                        SELECT 1 FROM [ordering].VendorOrders AS v
                        WHERE v.OrderId = o.Id AND v.PaymentMethodId IN @PaymentMethodIds)
                  )
              AND (
                    @HasDeliveryMethodIds = 0
                    OR EXISTS (
                        SELECT 1 FROM [ordering].VendorOrders AS v
                        WHERE v.OrderId = o.Id AND v.DeliveryMethodId IN @DeliveryMethodIds)
                  )
            """;

        object filter = BindFilters(
            request.CustomerId,
            search,
            statuses,
            paymentMethodIds,
            deliveryMethodIds,
            request.FromUtc,
            request.ToUtc);
        string countSql = $"SELECT COUNT(*) {baseSql};";
        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(countSql, filter, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                o.[Id] AS {nameof(AdminOrderListRow.Id)},
                o.[CustomerId] AS {nameof(AdminOrderListRow.CustomerId)},
                o.[UserId] AS {nameof(AdminOrderListRow.UserId)},
                o.[CustomerNameSnapshot] AS {nameof(AdminOrderListRow.Customer)},
                o.[StoreNameSnapshot] AS {nameof(AdminOrderListRow.Store)},
                o.[Status] AS {nameof(AdminOrderListRow.Status)},
                o.[SubtotalMinorUnits] AS {nameof(AdminOrderListRow.SubtotalMinorUnits)},
                o.[DiscountMinorUnits] AS {nameof(AdminOrderListRow.DiscountMinorUnits)},
                o.[TaxMinorUnits] AS {nameof(AdminOrderListRow.TaxMinorUnits)},
                o.[TotalMinorUnits] AS {nameof(AdminOrderListRow.TotalMinorUnits)},
                o.[Currency] AS {nameof(AdminOrderListRow.Currency)},
                o.[CreatedAtUtc] AS {nameof(AdminOrderListRow.CreatedAtUtc)}
            {baseSql}
            ORDER BY o.[CreatedAtUtc] DESC, o.[Id] DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        object parameters = BindFilters(
            request.CustomerId,
            search,
            statuses,
            paymentMethodIds,
            deliveryMethodIds,
            request.FromUtc,
            request.ToUtc,
            (page - 1) * pageSize,
            pageSize);

        List<AdminOrderListRow> rows = (await connection.QueryAsync<AdminOrderListRow>(
            new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).AsList();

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

    private static object BindFilters(
        Guid? customerId,
        string? search,
        int[] statuses,
        Guid[] paymentMethodIds,
        Guid[] deliveryMethodIds,
        DateTime? fromUtc,
        DateTime? toUtc,
        int? offset = null,
        int? pageSize = null) =>
        new
        {
            CustomerId = customerId,
            HasStatuses = statuses.Length > 0 ? 1 : 0,
            Statuses = statuses.Length > 0 ? statuses : [-1],
            Search = search,
            HasPaymentMethodIds = paymentMethodIds.Length > 0 ? 1 : 0,
            PaymentMethodIds = paymentMethodIds.Length > 0 ? paymentMethodIds : [Guid.Empty],
            HasDeliveryMethodIds = deliveryMethodIds.Length > 0 ? 1 : 0,
            DeliveryMethodIds = deliveryMethodIds.Length > 0 ? deliveryMethodIds : [Guid.Empty],
            FromUtc = fromUtc,
            ToUtc = toUtc,
            Offset = offset,
            PageSize = pageSize
        };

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

    private sealed record AdminOrderListRow(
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
