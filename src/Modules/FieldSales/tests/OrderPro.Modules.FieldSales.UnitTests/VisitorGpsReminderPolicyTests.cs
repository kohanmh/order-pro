using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.UnitTests;

public sealed class VisitorGpsReminderPolicyTests
{
    [Theory]
    [InlineData(7, 0, true)]
    [InlineData(7, 30, true)]
    [InlineData(20, 30, true)]
    [InlineData(7, 15, false)]
    [InlineData(6, 59, false)]
    [InlineData(21, 0, false)]
    public void ShouldEvaluateUsesConfiguredWindowAndInterval(int hour, int minute, bool expected)
    {
        DateTime localNow = new(2026, 11, 1, hour, minute, 20, DateTimeKind.Unspecified);

        bool actual = VisitorGpsReminderPolicy.ShouldEvaluate(
            localNow,
            new TimeOnly(7, 0),
            new TimeOnly(21, 0),
            30);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void ShouldEvaluateRejectsInvalidConfiguration()
    {
        bool actual = VisitorGpsReminderPolicy.ShouldEvaluate(
            new DateTime(2026, 11, 1, 8, 0, 0, DateTimeKind.Unspecified),
            new TimeOnly(21, 0),
            new TimeOnly(7, 0),
            0);

        Assert.False(actual);
    }
}
