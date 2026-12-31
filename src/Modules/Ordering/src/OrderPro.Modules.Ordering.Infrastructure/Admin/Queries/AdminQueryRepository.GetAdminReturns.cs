using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminReturns;

namespace OrderPro.Modules.Ordering.Infrastructure.Admin.Queries;

internal sealed partial class AdminQueryRepository
{
    public Task<IReadOnlyList<AdminReturnListItemResponse>> GetAdminReturnsAsync(int limit, Guid? orderId, string? status, string? search, bool hasCustomerMatch, Guid[] matchedCustomerIds, bool hasStatusMatch, string[] matchedStatuses, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (@Limit)
                r.Id,
                r.OrderId,
                r.CustomerId,
                r.Status,
                r.CreatedAtUtc,
                (SELECT COUNT(1) FROM [ordering].ReturnLines AS l WHERE l.ReturnId = r.Id) AS LineCount
            FROM [ordering].ReturnRequests AS r
            WHERE (@OrderId IS NULL OR r.OrderId = @OrderId)
              AND (@Status IS NULL OR r.Status = @Status)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), r.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), r.OrderId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), r.CustomerId) LIKE N'%' + @Search + N'%'
                    OR ISNULL(r.Status, N'') LIKE N'%' + @Search + N'%'
                    OR (@HasCustomerMatch = 1 AND r.CustomerId IN @CustomerIds)
                    OR (@HasStatusMatch = 1 AND r.Status IN @Statuses)
                  )
            ORDER BY r.CreatedAtUtc DESC, r.Id DESC;
            """;
        return executor.QueryAsync<AdminReturnListItemResponse>(QueryConsistency.Strong, "ordering.admin.getadminreturns", sql, new { Limit = limit, OrderId = orderId, Status = status, Search = search, HasCustomerMatch = hasCustomerMatch ? 1 : 0, CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty], HasStatusMatch = hasStatusMatch ? 1 : 0, Statuses = hasStatusMatch ? matchedStatuses : [string.Empty] }, cancellationToken);
    }
}
