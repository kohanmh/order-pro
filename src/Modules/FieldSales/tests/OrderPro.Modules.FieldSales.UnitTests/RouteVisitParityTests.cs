using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.UnitTests;

public sealed class RouteVisitParityTests
{
    [Fact]
    public void RepeatedStartKeepsFirstArrival()
    {
        DateTime now = DateTime.UtcNow;
        RouteVisit visit = Visit(now);
        Assert.True(visit.Start(now).IsSuccess);
        Assert.True(visit.Start(now.AddMinutes(5)).IsSuccess);
        Assert.Equal(now, visit.StartedAtUtc);
    }

    [Fact]
    public void OrderedOutcomeRequiresAssistedOrderId()
    {
        RouteVisit visit = Visit(DateTime.UtcNow);
        Assert.True(visit.Complete("ordered", null, null, DateTime.UtcNow).IsFailure);
        var orderId = Guid.NewGuid();
        Assert.True(visit.Complete("ordered", null, orderId, DateTime.UtcNow).IsSuccess);
        Assert.Equal("ordered", visit.Outcome);
        Assert.Equal(orderId, visit.AssistedOrderId);
    }

    [Fact]
    public void ClosedVisitCannotRestart()
    {
        RouteVisit visit = Visit(DateTime.UtcNow);
        Assert.True(visit.Start(DateTime.UtcNow).IsSuccess);
        Assert.True(visit.Complete("no_order", "", null, DateTime.UtcNow).IsSuccess);
        Assert.True(visit.Start(DateTime.UtcNow).IsFailure);
    }

    private static RouteVisit Visit(DateTime now) =>
        FieldSalesFactory.PlanVisit(date: DateOnly.FromDateTime(now.Date), now: now, clientKey: "offline:1");
}
