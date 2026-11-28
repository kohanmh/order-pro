using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.Modules.Ordering.Domain.VendorOrders;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Routing;

internal static class RouteAssignmentPolicy
{
    public static bool IsSameRoute(Guid existingRouteId, Guid requestedRouteId) =>
        existingRouteId == requestedRouteId;

    public static Result<int> NextSequence(IEnumerable<int> existing, int? requested)
    {
        if (requested is <= 0)
        {
            return Result.Failure<int>(RoutingErrors.InvalidSequences);
        }

        return requested ?? existing.DefaultIfEmpty(0).Max() + 1;
    }

    public static Result<RouteStop> CreateStop(Guid routeId, int sequence, Order order) =>
        RouteStop.Create(
            routeId,
            order.Id,
            sequence,
            order.DeliveryAddressSnapshot,
            order.RecipientNameSnapshot,
            order.RecipientPhoneSnapshot);

    public static Result EnsureRouteAcceptsOrders(DeliveryRouteStatus status) =>
        status == DeliveryRouteStatus.Planned
            ? Result.Success()
            : Result.Failure(RoutingErrors.RouteNotPlanned);

    public static Result EnsureOrderCanBeLoaded(
        OrderStatus status,
        VendorOrderStatus? branchStatus,
        string? deliveryAddress)
    {
        if (status is not (OrderStatus.Approved or OrderStatus.Processing or OrderStatus.PartiallyShipped or OrderStatus.Shipped))
        {
            return Result.Failure(RoutingErrors.OrderNotLoadable);
        }

        if (branchStatus is not (VendorOrderStatus.Approved or VendorOrderStatus.Processing or VendorOrderStatus.Shipped))
        {
            return Result.Failure(RoutingErrors.OrderBranchNotLoadable);
        }

        return string.IsNullOrWhiteSpace(deliveryAddress)
            ? Result.Failure(RoutingErrors.AddressSnapshotMissing)
            : Result.Success();
    }

    public static Result EnsureStopCanBeRemoved(DeliveryRouteStatus routeStatus, RouteStopStatus stopStatus)
    {
        if (routeStatus != DeliveryRouteStatus.Planned)
        {
            return Result.Failure(RoutingErrors.RouteNotPlanned);
        }

        return stopStatus == RouteStopStatus.Pending
            ? Result.Success()
            : Result.Failure(RoutingErrors.StopHasOutcome);
    }

    public static Result EnsureCanDispatch(DeliveryRoute route, Guid actor, bool administrator, int stopCount)
    {
        if (route.Status != DeliveryRouteStatus.Planned)
        {
            return Result.Failure(RoutingErrors.RouteNotPlanned);
        }

        if (stopCount <= 0)
        {
            return Result.Failure(RoutingErrors.RouteHasNoStops);
        }

        return administrator || actor == route.DriverId
            ? Result.Success()
            : Result.Failure(RoutingErrors.DispatchForbidden);
    }
}
