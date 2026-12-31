

namespace OrderPro.Modules.Ordering.Domain.RouteSettlements.RouteSettlementLines;

public interface IRouteSettlementLineCommandRepository : IGenericCommandRepository<RouteSettlementLine, Guid>
{
    Task<IReadOnlyList<RouteSettlementLine>> ListByRouteAsync(
        Guid routeId,
        CancellationToken cancellationToken = default);

}
