using OrderPro.Modules.FieldSales.Domain.Planning;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.UnitTests;

public sealed class StrictRoutePlanningMigrationTests
{
    private static readonly DateOnly Saturday = new(2026, 8, 8);
    private static readonly DateOnly Sunday = new(2026, 8, 9);

    [Fact]
    public void ScheduledDayHasOneEntryPerStop() => Assert.Equal(3, Plan(Fixture()).Count);

    [Fact]
    public void WrongWeekdayHasNoEntries() => Assert.Empty(Plan(Fixture(), Sunday));

    [Fact]
    public void StopsRetainWalkingSequence()
    {
        IReadOnlyList<PlannedVisit> rows = Plan(Fixture());
        Assert.Equal(rows.Select(r => r.Sequence).Order(), rows.Select(r => r.Sequence));
    }

    [Fact]
    public void InactiveRouteMembershipIsExcluded()
    {
        Data data = Fixture();
        data.Stops[0] = data.Stops[0] with { MembershipIsActive = false };
        Assert.Equal(2, Plan(data).Count);
    }

    [Fact]
    public void InactiveStoreIsExcluded()
    {
        Data data = Fixture();
        data.Stops[0] = data.Stops[0] with { StoreIsActive = false };
        Assert.Equal(2, Plan(data).Count);
    }

    [Fact]
    public void InactiveRouteHasNoEntries()
    {
        Data data = Fixture();
        data.Routes[0] = data.Routes[0] with { IsActive = false };
        Assert.Empty(Plan(data));
    }

    [Fact]
    public void InactiveVisitorHasNoEntries()
    {
        Data data = Fixture();
        data.Visitors[0] = data.Visitors[0] with { IsActive = false };
        Assert.Empty(Plan(data));
    }

    [Fact]
    public void SpecificSkipRemovesRound()
    {
        Data data = Fixture();
        data.Exceptions.Add(Exception(Saturday, data.Route, data.Visitor, ScheduleExceptionAction.Skip));
        Assert.Empty(Plan(data));
    }

    [Fact]
    public void RouteWideSkipCoversEveryVisitor()
    {
        Data data = Fixture();
        data.Exceptions.Add(Exception(Saturday, data.Route, null, ScheduleExceptionAction.Skip));
        Assert.Empty(Plan(data));
    }

    [Fact]
    public void VisitorWideSkipCoversEveryRoute()
    {
        Data data = Fixture();
        data.Exceptions.Add(Exception(Saturday, null, data.Visitor, ScheduleExceptionAction.Skip));
        Assert.Empty(Plan(data));
    }

    [Fact]
    public void ReassignmentMovesRoundToActiveCover()
    {
        Data data = Fixture();
        var cover = Guid.NewGuid();
        data.Visitors.Add(new PlanningVisitor(cover, true));
        data.Exceptions.Add(Exception(Saturday, data.Route, data.Visitor, ScheduleExceptionAction.Reassign, cover));
        Assert.All(Plan(data), row => Assert.Equal(cover, row.VisitorId));
    }

    [Fact]
    public void ReassignmentWithoutReplacementKeepsOriginal()
    {
        Data data = Fixture();
        data.Exceptions.Add(Exception(Saturday, data.Route, data.Visitor, ScheduleExceptionAction.Reassign));
        Assert.All(Plan(data), row => Assert.Equal(data.Visitor, row.VisitorId));
    }

    [Fact]
    public void ReassignmentToInactiveCoverKeepsOriginal()
    {
        Data data = Fixture();
        var cover = Guid.NewGuid();
        data.Visitors.Add(new PlanningVisitor(cover, false));
        data.Exceptions.Add(Exception(Saturday, data.Route, data.Visitor, ScheduleExceptionAction.Reassign, cover));
        Assert.All(Plan(data), row => Assert.Equal(data.Visitor, row.VisitorId));
    }

    [Fact]
    public void MoreSpecificExceptionWins()
    {
        Data data = Fixture();
        var cover = Guid.NewGuid();
        data.Visitors.Add(new PlanningVisitor(cover, true));
        data.Exceptions.Add(Exception(Saturday, data.Route, null, ScheduleExceptionAction.Skip));
        data.Exceptions.Add(Exception(Saturday, data.Route, data.Visitor, ScheduleExceptionAction.Reassign, cover));
        Assert.All(Plan(data), row => Assert.Equal(cover, row.VisitorId));
    }

    [Fact]
    public void ExceptionOnOtherDayIsIgnored()
    {
        Data data = Fixture();
        data.Exceptions.Add(Exception(Sunday, data.Route, data.Visitor, ScheduleExceptionAction.Skip));
        Assert.Equal(3, Plan(data).Count);
    }

    [Fact]
    public void FirstGenerationCreatesEveryStop() =>
        Assert.Equal(3, RoutePlanningPolicy.MissingVisits(Plan(Fixture()), []).Count);

    [Fact]
    public void SecondGenerationCreatesNothingAndReportsExisting()
    {
        Data data = Fixture();
        IReadOnlyList<PlannedVisit> first = Plan(data);
        ExistingVisitKey[] existing = first.Select(Key).ToArray();
        Assert.Empty(RoutePlanningPolicy.MissingVisits(Plan(data), existing));
        Assert.Equal(3, existing.Length);
    }

    [Fact]
    public void RegenerationDoesNotResetFinishedVisit()
    {
        Data data = Fixture();
        PlannedVisit row = Plan(data)[0];
        RouteVisit visit = FieldSalesFactory.PlanVisit(
            row.RouteId,
            row.VisitorId,
            row.StoreId,
            row.CustomerId,
            Saturday,
            row.Sequence,
            "legacy");
        Assert.True(visit.Start(DateTime.UtcNow).IsSuccess);
        Assert.True(visit.Complete("ordered", null, Guid.NewGuid(), DateTime.UtcNow).IsSuccess);
        IReadOnlyList<PlannedVisit> missing = RoutePlanningPolicy.MissingVisits(Plan(data), [Key(row)]);
        Assert.DoesNotContain(missing, x => x.StoreId == row.StoreId);
        Assert.Equal("done", visit.Status);
        Assert.Equal("ordered", visit.Outcome);
    }

    [Fact]
    public void StoreAddedLaterAppearsOnNextRun()
    {
        Data data = Fixture();
        ExistingVisitKey[] existing = Plan(data).Select(Key).ToArray();
        data.Stops.Add(new PlanningStop(data.Route, Guid.NewGuid(), Guid.NewGuid(), 9, true, true));
        IReadOnlyList<PlannedVisit> missing = RoutePlanningPolicy.MissingVisits(Plan(data), existing);
        Assert.Single(missing);
        Assert.Equal(9, missing[0].Sequence);
    }

    [Fact]
    public void RemovedStoreKeepsExistingVisit()
    {
        Data data = Fixture();
        var existing = Plan(data).Select(Key).ToList();
        data.Stops.RemoveAt(0);
        Assert.Empty(RoutePlanningPolicy.MissingVisits(Plan(data), existing));
        Assert.Equal(3, existing.Count);
    }

    [Fact]
    public void GenerationCarriesStoreCustomer()
    {
        Data data = Fixture();
        Assert.All(
            Plan(data),
            row => Assert.Equal(data.Stops.Single(stop => stop.StoreId == row.StoreId).CustomerId, row.CustomerId));
    }

    [Fact]
    public void EmptyDayCreatesNothingAndTouchesNothing()
    {
        IReadOnlyList<PlannedVisit> planned = Plan(Fixture(), Sunday);
        Assert.Empty(planned);
        Assert.Empty(RoutePlanningPolicy.MissingVisits(planned, []));
    }

    [Fact]
    public void TwoVisitorsAtSameStoreEachReceiveRow()
    {
        Data data = Fixture();
        var route2 = Guid.NewGuid();
        var visitor2 = Guid.NewGuid();
        data.Routes.Add(new PlanningRoute(route2, true));
        data.Visitors.Add(new PlanningVisitor(visitor2, true));
        data.Schedules.Add(Schedule(route2, visitor2));
        data.Stops.Add(new PlanningStop(route2, data.Stops[0].StoreId, data.Stops[0].CustomerId, 0, true, true));
        PlannedVisit[] rows = Plan(data).Where(row => row.StoreId == data.Stops[0].StoreId).ToArray();
        Assert.Equal(2, rows.Length);
        Assert.Equal(2, rows.Select(row => row.VisitorId).Distinct().Count());
    }

    private static ExistingVisitKey Key(PlannedVisit row) => new(row.VisitorId, row.StoreId);

    private static PlanningExceptionRule Exception(
        DateOnly day,
        Guid? route,
        Guid? visitor,
        ScheduleExceptionAction action,
        Guid? replacement = null) =>
        new(day, route, visitor, action, replacement);

    private static PlanningSchedule Schedule(Guid route, Guid visitor) =>
        new(route, visitor, true, 0, 1, 0);

    private static IReadOnlyList<PlannedVisit> Plan(Data data, DateOnly? day = null) =>
        RoutePlanningPolicy.Plan(day ?? Saturday, data.Schedules, data.Routes, data.Visitors, data.Stops, data.Exceptions);

    private static Data Fixture()
    {
        var data = new Data(Guid.NewGuid(), Guid.NewGuid());
        data.Routes.Add(new PlanningRoute(data.Route, true));
        data.Visitors.Add(new PlanningVisitor(data.Visitor, true));
        data.Schedules.Add(Schedule(data.Route, data.Visitor));
        for (int index = 0; index < 3; index++)
        {
            data.Stops.Add(new PlanningStop(data.Route, Guid.NewGuid(), Guid.NewGuid(), index, true, true));
        }

        return data;
    }

    private sealed class Data(Guid route, Guid visitor)
    {
        public Guid Route { get; } = route;

        public Guid Visitor { get; } = visitor;

        public List<PlanningRoute> Routes { get; } = [];

        public List<PlanningVisitor> Visitors { get; } = [];

        public List<PlanningSchedule> Schedules { get; } = [];

        public List<PlanningStop> Stops { get; } = [];

        public List<PlanningExceptionRule> Exceptions { get; } = [];
    }
}
