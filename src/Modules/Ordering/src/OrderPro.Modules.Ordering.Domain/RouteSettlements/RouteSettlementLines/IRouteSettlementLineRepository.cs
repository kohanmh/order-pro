

namespace OrderPro.Modules.Ordering.Domain.RouteSettlements.RouteSettlementLines;

public interface IRouteSettlementLineRepository
{
    Task<IReadOnlyList<RouteSettlementLine>> ListByRouteAsync(
        Guid routeId,
        CancellationToken cancellationToken = default);

    void Insert(RouteSettlementLine line);
}
