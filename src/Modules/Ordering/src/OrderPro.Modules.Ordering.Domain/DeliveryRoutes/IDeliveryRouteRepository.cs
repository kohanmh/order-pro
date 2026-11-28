

namespace OrderPro.Modules.Ordering.Domain.DeliveryRoutes;

public interface IDeliveryRouteRepository
{
    Task<DeliveryRoute?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DeliveryRoute>> ListAsync(
        DateOnly? serviceDate,
        Guid? driverId,
        DeliveryRouteStatus? status,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DeliveryRoute>> ListByDriverAsync(
        Guid driverId,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsByRouteNumberAsync(string routeNumber, CancellationToken cancellationToken = default);

    void Insert(DeliveryRoute route);
}
