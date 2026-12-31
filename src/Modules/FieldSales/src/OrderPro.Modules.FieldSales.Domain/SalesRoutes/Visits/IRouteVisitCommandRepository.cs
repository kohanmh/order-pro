using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.SalesRoutes;

public interface IRouteVisitCommandRepository : IGenericCommandRepository<RouteVisit, Guid>
{
    Task<RouteVisit?> GetOwnedAsync(Guid visitorId, Guid visitId, CancellationToken cancellationToken = default);

    Task<RouteVisit?> GetByClientOperationAsync(string clientOperationId, CancellationToken cancellationToken = default);

}
