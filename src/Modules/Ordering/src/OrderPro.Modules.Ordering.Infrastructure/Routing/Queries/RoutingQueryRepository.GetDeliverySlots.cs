using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Routing;
using OrderPro.Modules.Ordering.Application.Routing.Queries.GetDeliverySlots;

namespace OrderPro.Modules.Ordering.Infrastructure.Routing.Queries;

internal sealed partial class RoutingQueryRepository
{
    public Task<IReadOnlyList<DeliverySlotRow>> GetDeliverySlotsAsync(DateTime? from, DateTime? to, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                s.[Id],
                s.[VendorBranchId],
                s.[ServiceDate],
                s.[StartsAt],
                s.[EndsAt],
                s.[CapacityOrders],
                s.[ReservedOrders],
                s.[IsActive],
                s.[RowVersion]
            FROM [ordering].DeliverySlots AS s
            WHERE (@From IS NULL OR s.ServiceDate >= @From)
              AND (@To IS NULL OR s.ServiceDate <= @To)
            ORDER BY s.ServiceDate, s.StartsAt
            """;
        return executor.QueryAsync<DeliverySlotRow>(QueryConsistency.Strong, "ordering.routing.getdeliveryslots", sql, new { From = from, To = to }, cancellationToken);
    }
}
