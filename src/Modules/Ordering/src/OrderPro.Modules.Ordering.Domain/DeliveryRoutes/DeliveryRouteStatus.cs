

namespace OrderPro.Modules.Ordering.Domain.DeliveryRoutes;

public enum DeliveryRouteStatus
{
    Planned,
    Dispatched,
    Completed,
    Cancelled
}

public static class DriverRouteAccessPolicy
{
    public static bool CanList(bool authenticated, Guid actor, Guid routeDriver, bool isOperator) =>
        authenticated && actor != Guid.Empty && (isOperator || actor == routeDriver);

    public static bool CanMutate(bool authenticated, Guid actor, Guid routeDriver) =>
        authenticated && actor != Guid.Empty && actor == routeDriver;
}
