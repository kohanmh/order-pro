using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Intelligence;
using OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrderEconomics;

namespace OrderPro.Modules.Ordering.Infrastructure.Intelligence.Queries;

internal sealed partial class IntelligenceQueryRepository
{
    public Task<IntelligenceOrderEconomicsResponse?> GetIntelligenceOrderEconomicsAsync(Guid orderId, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                o.Id AS OrderId,
                o.SubtotalMinorUnits AS GrossMinorUnits,
                o.DiscountMinorUnits,
                o.TaxMinorUnits,
                o.TotalMinorUnits AS NetMinorUnits,
                o.Currency
            FROM [ordering].Orders AS o
            WHERE o.Id = @OrderId;
            """;
        return executor.QuerySingleOrDefaultAsync<IntelligenceOrderEconomicsResponse>(QueryConsistency.Strong, "ordering.intelligence.getintelligenceordereconomics", sql, new { OrderId = orderId }, cancellationToken);
    }
}
