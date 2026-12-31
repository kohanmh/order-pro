using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.VendorOrders;
using OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrders;
using Row = OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrders.GetVendorOrdersQueryHandler.Row;

namespace OrderPro.Modules.Ordering.Infrastructure.VendorOrders.Queries;

internal sealed partial class VendorOrdersQueryRepository
{
    public async Task<(int totalCount, IReadOnlyList<GetVendorOrdersQueryHandler.Row> rows)> GetVendorOrdersAsync(GetVendorOrdersQuery request, string? status, string? search, bool hasBranchMatch, Guid[] matchedBranchIds, bool hasStatusMatch, string[] matchedStatuses, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [ordering].VendorOrders AS v
            LEFT JOIN [ordering].PaymentMethods AS pm ON pm.Id = v.PaymentMethodId
            LEFT JOIN [ordering].DeliveryMethods AS dm ON dm.Id = v.DeliveryMethodId
            LEFT JOIN [ordering].Orders AS o ON o.Id = v.OrderId
            WHERE (@OrderId IS NULL OR v.OrderId = @OrderId)
              AND (@VendorBranchId IS NULL OR v.VendorBranchId = @VendorBranchId)
              AND (@Status IS NULL OR v.Status = @Status)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), v.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), v.OrderId) LIKE N'%' + @Search + N'%'
                    OR o.CustomerNameSnapshot LIKE N'%' + @Search + N'%'
                    OR o.StoreNameSnapshot LIKE N'%' + @Search + N'%'
                    OR o.VendorNameSnapshot LIKE N'%' + @Search + N'%'
                    OR pm.Name LIKE N'%' + @Search + N'%'
                    OR dm.Name LIKE N'%' + @Search + N'%'
                    OR (@HasBranchMatch = 1 AND v.VendorBranchId IN @BranchIds)
                    OR (@HasStatusMatch = 1 AND v.Status IN @Statuses)
                  )
            """;

        var filter = new
        {
            request.OrderId,
            request.VendorBranchId,
            Status = status,
            Search = search,
            HasBranchMatch = hasBranchMatch ? 1 : 0,
            BranchIds = hasBranchMatch ? matchedBranchIds : [Guid.Empty],
            HasStatusMatch = hasStatusMatch ? 1 : 0,
            Statuses = hasStatusMatch ? matchedStatuses : [string.Empty]
        };

        int totalCount = await executor.ExecuteScalarAsync<int>(QueryConsistency.Strong, "ordering.vendororders.getvendororders.count",
            $"SELECT COUNT(*) {baseSql};",
            filter, cancellationToken);

        string dataSql =
            $"""
            SELECT
                v.Id AS {nameof(Row.Id)},
                v.VendorBranchId AS {nameof(Row.VendorBranchId)},
                v.Status AS {nameof(Row.Status)},
                v.PaymentMethodId AS {nameof(Row.PaymentMethodId)},
                v.DeliveryMethodId AS {nameof(Row.DeliveryMethodId)},
                v.SubtotalMinorUnits AS {nameof(Row.SubtotalMinorUnits)},
                v.RowVersion AS {nameof(Row.RowVersion)},
                v.CreatedAtUtc AS {nameof(Row.CreatedAtUtc)},
                pm.Name AS {nameof(Row.PaymentMethodName)},
                dm.Name AS {nameof(Row.DeliveryMethodName)},
                o.CustomerId AS {nameof(Row.CustomerId)},
                o.StoreId AS {nameof(Row.StoreId)},
                o.CustomerNameSnapshot AS {nameof(Row.CustomerName)},
                o.StoreNameSnapshot AS {nameof(Row.StoreName)}
            {baseSql}
            ORDER BY v.CreatedAtUtc DESC, v.Id DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new
        {
            request.OrderId,
            request.VendorBranchId,
            Status = status,
            Search = search,
            filter.HasBranchMatch,
            filter.BranchIds,
            filter.HasStatusMatch,
            filter.Statuses,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        IReadOnlyList<GetVendorOrdersQueryHandler.Row> rows = await executor.QueryAsync<GetVendorOrdersQueryHandler.Row>(QueryConsistency.Strong, "ordering.vendororders.getvendororders.page",
            dataSql,
            parameters, cancellationToken);
        return (totalCount, rows);
    }

}
