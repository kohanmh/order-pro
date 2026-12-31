using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Intelligence;
using OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrders;
using LineRow = OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrders.GetIntelligenceOrdersQueryHandler.LineRow;

namespace OrderPro.Modules.Ordering.Infrastructure.Intelligence.Queries;

internal sealed partial class IntelligenceQueryRepository
{
    public Task<IReadOnlyList<GetIntelligenceOrdersQueryHandler.LineRow>> GetIntelligenceOrdersLinesAsync(Guid[] orderIds, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                l.[Id],
                l.[OrderId],
                l.[ProductId],
                l.[VendorProductId],
                l.[VendorBranchId],
                l.[Quantity],
                l.[UnitPriceMinorUnits],
                l.[DiscountMinorUnits],
                l.[TaxMinorUnits],
                l.[Currency]
            FROM [ordering].OrderLines AS l
            WHERE l.[OrderId] IN @OrderIds
            ORDER BY l.[Id];
            """;
        return executor.QueryAsync<GetIntelligenceOrdersQueryHandler.LineRow>(QueryConsistency.Strong, "ordering.intelligence.getintelligenceorderslinesasync", sql, new { OrderIds = orderIds }, cancellationToken);
    }
}
