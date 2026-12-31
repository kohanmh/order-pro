using OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrders;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Ordering.Application.Intelligence;
using OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrder;


namespace OrderPro.Modules.Ordering.Infrastructure.Intelligence.Queries;

internal sealed partial class IntelligenceQueryRepository
{
    public Task<(GetIntelligenceOrderQueryHandler.OrderRow? order, IReadOnlyList<IntelligenceOrderLineResponse> lines)> GetIntelligenceOrderAsync(Guid orderId, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                o.Id,
                o.UserId,
                o.CustomerId,
                o.Status,
                o.SubtotalMinorUnits,
                o.DiscountMinorUnits,
                o.TaxMinorUnits,
                o.TotalMinorUnits,
                o.Currency,
                o.CreatedAtUtc
            FROM [ordering].Orders AS o
            WHERE o.Id = @OrderId;

            SELECT
                l.Id,
                l.ProductId,
                l.VendorProductId,
                l.VendorBranchId,
                l.Quantity,
                l.UnitPriceMinorUnits,
                l.DiscountMinorUnits,
                l.TaxMinorUnits,
                l.Currency
            FROM [ordering].OrderLines AS l
            WHERE l.OrderId = @OrderId
            ORDER BY l.Id;
            """;
        return executor.QueryBatchAsync(QueryConsistency.Strong, "ordering.intelligence.getintelligenceorder", sql, new { OrderId = orderId },
            QueryResultSet.Read<GetIntelligenceOrderQueryHandler.OrderRow>().Select(static rows => rows.SingleOrDefault()).Then(QueryResultSet.Read<IntelligenceOrderLineResponse>()), cancellationToken);
    }
}
