using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminReturn;
using ReturnRow = OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminReturn.GetAdminReturnQueryHandler.ReturnRow;

namespace OrderPro.Modules.Ordering.Infrastructure.Admin.Queries;

internal sealed partial class AdminQueryRepository
{
    public Task<GetAdminReturnQueryHandler.ReturnRow?> GetAdminReturnHeaderAsync(Guid returnId, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                r.Id,
                r.OrderId,
                r.CustomerId,
                r.Status,
                r.CreatedAtUtc
            FROM [ordering].ReturnRequests AS r
            WHERE r.Id = @ReturnId;
            """;
        return executor.QuerySingleOrDefaultAsync<GetAdminReturnQueryHandler.ReturnRow>(QueryConsistency.Strong, "ordering.admin.getadminreturnheaderasync", sql, new { ReturnId = returnId }, cancellationToken);
    }
}
