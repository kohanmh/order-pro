using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Returns;
using OrderPro.Modules.Ordering.Application.Returns.Queries.GetDriverLiabilities;

namespace OrderPro.Modules.Ordering.Infrastructure.Returns.Queries;

internal sealed partial class ReturnsQueryRepository
{
    public Task<IReadOnlyList<GetDriverLiabilitiesQueryHandler.LiabilityRow>> GetDriverLiabilitiesAsync(Guid? driverId, string? status, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                l.Id,
                l.DriverId,
                l.RouteId,
                l.OrderLineId,
                l.ProductId,
                l.Quantity,
                l.UnitPriceMinorUnits,
                l.AmountMinorUnits,
                l.Reason,
                l.Status,
                l.Note,
                l.RowVersion
            FROM [ordering].DriverLiabilities AS l
            WHERE (@DriverId IS NULL OR l.DriverId = @DriverId)
              AND (@Status IS NULL OR l.Status = @Status)
            ORDER BY l.CreatedAtUtc DESC, l.Id DESC;
            """;
        return executor.QueryAsync<GetDriverLiabilitiesQueryHandler.LiabilityRow>(QueryConsistency.Eventual, "ordering.returns.getdriverliabilities", sql, new { DriverId = driverId, Status = status }, cancellationToken);
    }
}
