namespace OrderPro.Modules.FieldSales.Domain.SalesRoutes;

public interface IRouteStoreRepository
{
    Task<RouteStore?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<RouteStore?> GetActiveStopAsync(Guid routeId, Guid storeId, CancellationToken cancellationToken = default);

    Task<RouteStore?> GetStopAsync(Guid routeId, Guid storeId, CancellationToken cancellationToken = default);

    void Insert(RouteStore store);

    void Delete(RouteStore store);
}

public interface IRouteScheduleRepository
{
    Task<RouteSchedule?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RouteSchedule>> ListActiveForRouteAsync(
        Guid routeId,
        CancellationToken cancellationToken = default);

    void Insert(RouteSchedule schedule);

    void Delete(RouteSchedule schedule);

    void SetOriginalRowVersion(RouteSchedule schedule, byte[] rowVersion);
}

public interface IScheduleExceptionRepository
{
    Task<ScheduleException?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ScheduleException>> ListForDayAsync(
        DateOnly day,
        CancellationToken cancellationToken = default);

    void Insert(ScheduleException exception);

    void Delete(ScheduleException exception);
}

public interface IRouteVisitRepository
{
    Task<RouteVisit?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<RouteVisit?> GetOwnedAsync(Guid visitorId, Guid visitId, CancellationToken cancellationToken = default);

    Task<RouteVisit?> GetByClientOperationAsync(string clientOperationId, CancellationToken cancellationToken = default);

    void Insert(RouteVisit visit);

    void Delete(RouteVisit visit);
}

public interface IAssistedOrderRepository
{
    Task<AssistedOrder?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<AssistedOrder?> GetByClientOperationAsync(string clientOperationId, CancellationToken cancellationToken = default);

    void Insert(AssistedOrder order);
}
