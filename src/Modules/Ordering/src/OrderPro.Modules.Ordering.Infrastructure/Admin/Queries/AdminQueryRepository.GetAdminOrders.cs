using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.Orders.GetAdminOrders;
using AdminOrderListRow = OrderPro.Modules.Ordering.Application.Admin.Queries.Orders.GetAdminOrders.GetAdminOrdersQueryHandler.AdminOrderListRow;

namespace OrderPro.Modules.Ordering.Infrastructure.Admin.Queries;

internal sealed partial class AdminQueryRepository
{
    public async Task<(int totalCount, IReadOnlyList<GetAdminOrdersQueryHandler.AdminOrderListRow> rows)> GetAdminOrdersAsync(GetAdminOrdersQuery request, string? search, int[] statuses, Guid[] paymentMethodIds, Guid[] deliveryMethodIds, int page, int pageSize, CancellationToken cancellationToken)
    {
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
        int totalCount = await executor.ExecuteScalarAsync<int>(QueryConsistency.Strong, "ordering.admin.getadminorders.count", countSql, filter, cancellationToken);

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

        IReadOnlyList<GetAdminOrdersQueryHandler.AdminOrderListRow> rows = await executor.QueryAsync<GetAdminOrdersQueryHandler.AdminOrderListRow>(QueryConsistency.Strong, "ordering.admin.getadminorders.page", dataSql, parameters, cancellationToken);
        return (totalCount, rows);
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
}
