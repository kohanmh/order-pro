using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Routing;

internal sealed class DeliveryRouteCommandRepository(CommandRepositoryContext<OrderingDbContext> context) : GenericCommandRepository<DeliveryRoute, Guid, OrderingDbContext>(context), IDeliveryRouteCommandRepository
{
    public override Task<DeliveryRoute?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<DeliveryRoute>(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<DeliveryRoute>> ListAsync(
        DateOnly? serviceDate,
        Guid? driverId,
        DeliveryRouteStatus? status,
        CancellationToken cancellationToken = default)
    {
        return await LoadRelatedOrderedAsync<DeliveryRoute, DateTime>(x => (!serviceDate.HasValue || x.ServiceDate == serviceDate) && (!driverId.HasValue || x.DriverId == driverId) && (!status.HasValue || x.Status == status), x => x.CreatedAtUtc, true, false, cancellationToken);
    }

    public async Task<IReadOnlyList<DeliveryRoute>> ListByDriverAsync(
        Guid driverId,
        CancellationToken cancellationToken = default) =>
        await LoadRelatedOrderedAsync<DeliveryRoute, DateOnly>(x => x.DriverId == driverId, x => x.ServiceDate, true, false, cancellationToken);

    public Task<bool> ExistsByRouteNumberAsync(string routeNumber, CancellationToken cancellationToken = default) =>
        ExistsRelatedAsync<DeliveryRoute>(x => x.RouteNumber == routeNumber, cancellationToken);

}
