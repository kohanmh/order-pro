namespace OrderPro.Modules.Ordering.Domain.DeliveryRoutes;

public interface IDeliveryRouteCommandRepository : IGenericCommandRepository<DeliveryRoute, Guid>
{
    Task<IReadOnlyList<DeliveryRoute>> ListAsync(
        DateOnly? serviceDate,
        Guid? driverId,
        DeliveryRouteStatus? status,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DeliveryRoute>> ListByDriverAsync(
        Guid driverId,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsByRouteNumberAsync(string routeNumber, CancellationToken cancellationToken = default);

}
