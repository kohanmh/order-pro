using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.SalesRoutes;

public interface IRouteScheduleCommandRepository : IGenericCommandRepository<RouteSchedule, Guid>
{
    Task<IReadOnlyList<RouteSchedule>> ListActiveForRouteAsync(
        Guid routeId,
        CancellationToken cancellationToken = default);

    void SetOriginalRowVersion(RouteSchedule schedule, byte[] rowVersion);
}
