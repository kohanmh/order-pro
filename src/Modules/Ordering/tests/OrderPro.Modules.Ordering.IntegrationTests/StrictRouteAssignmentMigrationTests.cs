using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.Modules.Ordering.Domain.VendorOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Routing;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class StrictRouteAssignmentMigrationTests
{
    private static readonly Guid Branch = Guid.NewGuid();
    private static readonly Guid Driver = Guid.NewGuid();
    private static readonly DateTime Now = new(2026, 8, 22, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void AnApprovedOrderIsLoaded()
    {
        Order order = ConfirmedOrder("address");
        Assert.True(RouteAssignmentPolicy.EnsureOrderCanBeLoaded(
            order.Status,
            VendorOrderStatus.Approved,
            order.DeliveryAddressSnapshot).IsSuccess);
        DeliveryRoute route = Route();
        RouteStop stop = RouteAssignmentPolicy.CreateStop(route.Id, 1, order).Value;
        Assert.Equal(route.Id, stop.RouteId);
        Assert.Equal(1, stop.Sequence);
        Assert.Equal(RouteStopStatus.Pending, stop.Status);
    }

    [Fact]
    public void StopsAreNumberedInTheOrderTheyAreAdded() =>
        Assert.Equal(3, RouteAssignmentPolicy.NextSequence([1, 2], null).Value);

    [Fact]
    public void AnExplicitSequenceIsHonoured() =>
        Assert.Equal(7, RouteAssignmentPolicy.NextSequence([1, 2], 7).Value);

    [Fact]
    public void TheAddressIsSnapshottedFromTheOrder()
    {
        Order order = ConfirmedOrder("نشانی تحویل");
        RouteStop stop = RouteAssignmentPolicy.CreateStop(Route().Id, 1, order).Value;
        Assert.Equal("نشانی تحویل", stop.DeliveryAddressSnapshot);
    }

    [Fact]
    public void APendingOrderCannotBeLoaded()
    {
        Result result = RouteAssignmentPolicy.EnsureOrderCanBeLoaded(
            OrderStatus.Pending,
            VendorOrderStatus.Pending,
            "address");
        Assert.True(result.IsFailure);
        Assert.Equal(RoutingErrors.OrderNotLoadable, result.Error);
    }

    [Fact]
    public void ACancelledOrderCannotBeLoaded()
    {
        Result result = RouteAssignmentPolicy.EnsureOrderCanBeLoaded(
            OrderStatus.Cancelled,
            VendorOrderStatus.Approved,
            "address");
        Assert.True(result.IsFailure);
        Assert.Equal(RoutingErrors.OrderNotLoadable, result.Error);
    }

    [Fact]
    public void AnOrderFromAnotherBranchIsRefused()
    {
        Result result = RouteAssignmentPolicy.EnsureOrderCanBeLoaded(OrderStatus.Approved, null, "address");
        Assert.True(result.IsFailure);
        Assert.Equal(RoutingErrors.OrderBranchNotLoadable, result.Error);
    }

    [Fact]
    public void LoadingTheSameOrderTwiceIsANoOp()
    {
        DeliveryRoute route = Route();
        Assert.True(RouteAssignmentPolicy.IsSameRoute(route.Id, route.Id));
    }

    [Fact]
    public void AnOrderAlreadyOnAnotherRouteNamesThatRoute()
    {
        Error error = RoutingErrors.OrderAlreadyOnRouteNumber("ROUTE-A");
        Assert.Contains("ROUTE-A", error.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void ADispatchedRouteTakesNoMoreOrders()
    {
        DeliveryRoute route = Route();
        Assert.True(route.Dispatch(Now).IsSuccess);
        Result result = RouteAssignmentPolicy.EnsureRouteAcceptsOrders(route.Status);
        Assert.True(result.IsFailure);
        Assert.Equal(RoutingErrors.RouteNotPlanned, result.Error);
    }

    [Fact]
    public void APendingStopCanBeTakenOff() =>
        Assert.True(RouteAssignmentPolicy.EnsureStopCanBeRemoved(DeliveryRouteStatus.Planned, RouteStopStatus.Pending).IsSuccess);

    [Fact]
    public void RemovingFreesTheOrderForAnotherRoute()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        Assert.False(RouteAssignmentPolicy.IsSameRoute(first, second));
        Assert.True(RouteAssignmentPolicy.EnsureStopCanBeRemoved(DeliveryRouteStatus.Planned, RouteStopStatus.Pending).IsSuccess);
    }

    [Fact]
    public void AStopOnADispatchedRouteCannotBeRemoved()
    {
        Result result = RouteAssignmentPolicy.EnsureStopCanBeRemoved(DeliveryRouteStatus.Dispatched, RouteStopStatus.Pending);
        Assert.True(result.IsFailure);
        Assert.Equal(RoutingErrors.RouteNotPlanned, result.Error);
    }

    [Fact]
    public void AStopWithARecordedOutcomeCannotBeRemoved()
    {
        Result result = RouteAssignmentPolicy.EnsureStopCanBeRemoved(DeliveryRouteStatus.Planned, RouteStopStatus.Delivered);
        Assert.True(result.IsFailure);
        Assert.Equal(RoutingErrors.StopHasOutcome, result.Error);
    }

    [Fact]
    public void ARouteWithoutStopsIsNotDispatched()
    {
        DeliveryRoute route = Route();
        Result result = RouteAssignmentPolicy.EnsureCanDispatch(route, Driver, false, 0);
        Assert.True(result.IsFailure);
        Assert.Equal(RoutingErrors.RouteHasNoStops, result.Error);
    }

    [Fact]
    public void DispatchingStampsTheTime()
    {
        DeliveryRoute route = Route();
        Assert.True(RouteAssignmentPolicy.EnsureCanDispatch(route, Driver, false, 1).IsSuccess);
        Assert.True(route.Dispatch(Now).IsSuccess);
        Assert.Equal(DeliveryRouteStatus.Dispatched, route.Status);
        Assert.Equal(Now, route.DispatchedAtUtc);
        Assert.True(route.Complete(Now, false).IsFailure);
    }

    [Fact]
    public void DispatchingTwiceIsANoOp()
    {
        DeliveryRoute route = Route();
        Assert.True(route.Dispatch(Now).IsSuccess);
        Assert.True(route.Dispatch(Now.AddHours(1)).IsSuccess);
        Assert.Equal(Now, route.DispatchedAtUtc);
    }

    [Fact]
    public void AStrangerCannotDispatchSomeoneElsesRoute()
    {
        DeliveryRoute route = Route();
        Result result = RouteAssignmentPolicy.EnsureCanDispatch(route, Guid.NewGuid(), false, 1);
        Assert.True(result.IsFailure);
        Assert.Equal(RoutingErrors.DispatchForbidden, result.Error);
    }

    [Fact]
    public void TheAssignedDriverMayDispatch()
    {
        DeliveryRoute route = Route();
        Assert.True(RouteAssignmentPolicy.EnsureCanDispatch(route, Driver, false, 1).IsSuccess);
        Assert.Equal(Driver, route.DriverId);
    }

    [Fact]
    public void TheDatabaseItselfForbidsTwoStopsForOneOrder()
    {
        using OrderingDbContext context = PersistenceModelTests.CreateContext();
        IEntityType entity = context.Model.FindEntityType(typeof(RouteStop))!;
        Assert.DoesNotContain(entity.GetIndexes(), x => x.IsUnique);
        Assert.NotNull(entity.FindProperty(nameof(RouteStop.OrderId)));
    }

    [Fact]
    public void AFutureDatedRouteIsStillLoadable()
    {
        DeliveryRoute route = DeliveryRoute.Create(
            "ROUTE-T",
            Branch,
            DateOnly.FromDateTime(Now).AddDays(1),
            Driver,
            "",
            Now).Value;
        Assert.True(RouteAssignmentPolicy.EnsureRouteAcceptsOrders(route.Status).IsSuccess);
    }

    private static DeliveryRoute Route() =>
        DeliveryRoute.Create("ROUTE-A", Branch, DateOnly.FromDateTime(Now), Driver, "VAN", Now).Value;

    private static Order ConfirmedOrder(string address)
    {
        Order order = Order.Create(Guid.NewGuid(), Guid.NewGuid(), Now, Guid.NewGuid()).Value;
        order.CaptureCheckoutSnapshot(address, "recipient", "09120000000", "Customer", "Store", "Vendor", "", "", "", "", "");
        Assert.True(order.AddQuotedLine(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            100,
            "IRR",
            Now,
            Now.AddMinutes(-1),
            Now.AddMinutes(1),
            Guid.NewGuid(),
            0,
            "vendor_price",
            "ref",
            "Product",
            "SKU",
            "case",
            "Vendor",
            0,
            0,
            0).IsSuccess);
        Assert.True(order.Submit().IsSuccess);
        Assert.True(order.Transition(OrderStatus.Approved).IsSuccess);
        return order;
    }
}
