using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Routing;

internal sealed class RouteStopCommandRepository(CommandRepositoryContext<OrderingDbContext> context) : GenericCommandRepository<RouteStop, Guid, OrderingDbContext>(context), IRouteStopCommandRepository
{
    public override Task<RouteStop?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<RouteStop>(x => x.Id == id, cancellationToken);

    public Task<RouteStop?> GetOnRouteAsync(Guid routeId, Guid stopId, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<RouteStop>(x => x.RouteId == routeId && x.Id == stopId, cancellationToken);

    public Task<RouteStop?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<RouteStop>(x => x.OrderId == orderId, cancellationToken);

    public async Task<IReadOnlyList<RouteStop>> ListByRouteAsync(
        Guid routeId,
        CancellationToken cancellationToken = default) =>
        await LoadRelatedOrderedAsync<RouteStop, int>(x => x.RouteId == routeId, x => x.Sequence, false, true, cancellationToken);

}
