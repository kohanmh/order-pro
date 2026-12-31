using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Ordering.Domain.RouteSettlements.RouteSettlementLines;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Settlements;

internal sealed class RouteSettlementLineCommandRepository(CommandRepositoryContext<OrderingDbContext> context) : GenericCommandRepository<RouteSettlementLine, Guid, OrderingDbContext>(context), IRouteSettlementLineCommandRepository
{
    public async Task<IReadOnlyList<RouteSettlementLine>> ListByRouteAsync(
        Guid routeId,
        CancellationToken cancellationToken = default) =>
        await LoadRelatedAsync<RouteSettlementLine>(x => x.RouteId == routeId, cancellationToken, tracked: false);

}
