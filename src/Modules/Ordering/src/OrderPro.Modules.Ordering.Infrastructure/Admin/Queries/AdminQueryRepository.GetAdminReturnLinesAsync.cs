using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminReturn;


namespace OrderPro.Modules.Ordering.Infrastructure.Admin.Queries;

internal sealed partial class AdminQueryRepository
{
    public Task<IReadOnlyList<AdminReturnLineResponse>> GetAdminReturnLinesAsync(Guid returnId, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                l.Id,
                l.OrderLineId,
                l.Quantity,
                l.ProductNameSnapshot,
                l.ProductSkuSnapshot,
                l.UnitPriceMinorUnits,
                l.Reason
            FROM [ordering].ReturnLines AS l
            WHERE l.ReturnId = @ReturnId
            ORDER BY l.Id;
            """;
        return executor.QueryAsync<AdminReturnLineResponse>(QueryConsistency.Strong, "ordering.admin.getadminreturnlinesasync", sql, new { ReturnId = returnId }, cancellationToken);
    }
}
