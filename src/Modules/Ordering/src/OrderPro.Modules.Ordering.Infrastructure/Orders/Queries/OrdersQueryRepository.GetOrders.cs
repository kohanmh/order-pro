using System.Data;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrders;
using OrderPro.Modules.Ordering.Application.Admin.Queries.SearchAdminOrders;
using OrderListRow = OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrders.GetOrdersQueryHandler.OrderListRow;
using StatusCountRow = OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrders.GetOrdersQueryHandler.StatusCountRow;

namespace OrderPro.Modules.Ordering.Infrastructure.Orders.Queries;

internal sealed partial class OrdersQueryRepository
{
    public Task<IReadOnlyList<OrderListRow>> GetOrdersPageAsync(GetOrdersQuery request, int[] statuses, string? search, OrderSearchCursor? cursor, int take, CancellationToken cancellationToken)
    {
        const string sql = """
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
        var parameters = new DynamicParameters();
        parameters.Add("ActorUserId", request.ActorUserId);
        parameters.Add("SessionActorUserId", request.SessionActorUserId);
        parameters.Add("CustomerId", request.CustomerId);
        parameters.Add("StoreId", request.StoreId);
        parameters.Add("FilterByCreator", request.FilterByCreator ? 1 : 0);
        parameters.Add("HasStatuses", statuses.Length > 0 ? 1 : 0);
        parameters.Add("Statuses", statuses.Length > 0 ? statuses : [-1]);
        parameters.Add("Search", search);
        parameters.Add("CreatedAtUtc", cursor?.CreatedAtUtc, DbType.DateTime2);
        parameters.Add("Id", cursor?.Id);
        parameters.Add("Take", take, DbType.Int32);
        return executor.QueryAsync<OrderListRow>(QueryConsistency.Strong, "ordering.orders.page", sql, parameters, cancellationToken);
    }
    public Task<IReadOnlyList<StatusCountRow>> GetOrderStatusCountsAsync(GetOrdersQuery request, string? search, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                o.[Status],
                COUNT(*) AS Total
            FROM [ordering].Orders AS o
            WHERE (@FilterByCreator = 0 OR (
                    o.CreatedByUserId = @ActorUserId
                    OR (
                        o.CreatedByUserId IS NULL
                        AND (o.UserId = @ActorUserId OR o.UserId = @SessionActorUserId)
                    )
                  ))
              AND o.[CustomerId] = @CustomerId
              AND o.[StoreId] = @StoreId
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), o.Id) LIKE N'%' + @Search + N'%'
                    OR o.[StoreNameSnapshot] LIKE N'%' + @Search + N'%'
                    OR o.[VendorNameSnapshot] LIKE N'%' + @Search + N'%'
                    OR o.[CustomerNameSnapshot] LIKE N'%' + @Search + N'%'
                    OR (
                        N'ORD-' + CONVERT(char(8), o.CreatedAtUtc, 112) + N'-'
                        + UPPER(LEFT(REPLACE(CONVERT(nvarchar(36), o.Id), N'-', N''), 8))
                    ) LIKE N'%' + @Search + N'%'
                  )
            GROUP BY o.[Status];
            """;
        var parameters = new { request.ActorUserId, request.SessionActorUserId, request.CustomerId, request.StoreId, FilterByCreator = request.FilterByCreator ? 1 : 0, Search = search };
        return executor.QueryAsync<StatusCountRow>(QueryConsistency.Strong, "ordering.orders.status-counts", sql, parameters, cancellationToken);
    }
}
