using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.SalesRoutes;

public interface IRouteStoreCommandRepository : IGenericCommandRepository<RouteStore, Guid>
{
    Task<RouteStore?> GetActiveStopAsync(Guid routeId, Guid storeId, CancellationToken cancellationToken = default);

    Task<RouteStore?> GetStopAsync(Guid routeId, Guid storeId, CancellationToken cancellationToken = default);

}
