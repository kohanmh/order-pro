using OrderPro.Modules.Ordering.Domain.RouteSettlements.RouteSettlementLines;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Settlements;

internal sealed class RouteSettlementLineRepository(OrderingDbContext context) : IRouteSettlementLineRepository
{
    public async Task<IReadOnlyList<RouteSettlementLine>> ListByRouteAsync(
        Guid routeId,
        CancellationToken cancellationToken = default) =>
        await context.RouteSettlementLines.AsNoTracking()
            .Where(x => x.RouteId == routeId)
            .ToListAsync(cancellationToken);

    public void Insert(RouteSettlementLine line) => context.RouteSettlementLines.Add(line);
}
