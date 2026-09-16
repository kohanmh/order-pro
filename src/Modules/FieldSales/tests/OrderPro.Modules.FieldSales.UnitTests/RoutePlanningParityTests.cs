using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;

namespace OrderPro.Modules.FieldSales.UnitTests;

public sealed class RoutePlanningParityTests
{
    [Fact]
    public void CadenceUsesSaturdayFirstWeekAndCycleOffset()
    {
        var saturday = new DateOnly(2026, 8, 22);
        int week = System.Globalization.ISOWeek.GetWeekOfYear(saturday.ToDateTime(TimeOnly.MinValue));
        RouteSchedule rule = FieldSalesFactory.Schedule(0, 2, week % 2);
        Assert.True(rule.OccursOn(saturday));
        Assert.False(rule.OccursOn(saturday.AddDays(7)));
    }

    [Fact]
    public void ReassignmentWithoutReplacementIsRetainedForSafeFallback()
    {
        ScheduleException value = FieldSalesFactory.Value(ScheduleException.Create(
            DateOnly.FromDateTime(DateTime.UtcNow),
            Guid.NewGuid(),
            null,
            ScheduleExceptionAction.Reassign,
            null,
            "",
            DateTime.UtcNow));
        Assert.Null(value.ReplacementVisitorId);
    }

    [Fact]
    public void VerificationDistanceIsBounded() =>
        Assert.True(VisitVerificationPolicy.Create(
            "strict",
            true,
            5,
            false,
            false,
            VerificationMode.Any,
            true,
            false,
            DateTime.UtcNow).IsFailure);
}
