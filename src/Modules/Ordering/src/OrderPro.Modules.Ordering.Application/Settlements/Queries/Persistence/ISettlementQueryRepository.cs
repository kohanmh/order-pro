using OrderPro.Modules.Ordering.Application.Settlements;

namespace OrderPro.Modules.Ordering.Application.Settlements.Queries.Persistence;

internal interface ISettlementQueryRepository : IQueryRepository
{
    Task<Guid?> FindRouteAsync(Guid routeId, CancellationToken cancellationToken);
    Task<IReadOnlyList<SettlementPlanRow>> LoadPlanRowsAsync(Guid routeId, CancellationToken cancellationToken);
}
