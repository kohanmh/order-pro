using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class DiscountSchemeLoadTelemetryTests
{
    [Fact]
    public void Snapshot_keeps_counts_after_later_async_work()
    {
        DiscountSchemeLoadTelemetry.End();
        var telemetry = DiscountSchemeLoadTelemetry.Begin();
        telemetry.SqlCommandCount = 4;
        telemetry.CandidateDiscountCount = 12;
        telemetry.LoadedDiscountCount = 12;

        var snapshot = DiscountSchemeLoadTelemetry.Snapshot();
        DiscountSchemeLoadTelemetry.End();

        Assert.Equal(4, snapshot.SqlCommandCount);
        Assert.Equal(12, snapshot.CandidateDiscountCount);
        Assert.Equal(12, snapshot.LoadedDiscountCount);
        Assert.Null(DiscountSchemeLoadTelemetry.Current);
    }

    [Fact]
    public void Begin_reuses_existing_scope_instead_of_resetting_counters()
    {
        DiscountSchemeLoadTelemetry.End();
        var first = DiscountSchemeLoadTelemetry.Begin();
        first.SqlCommandCount = 3;
        var second = DiscountSchemeLoadTelemetry.Begin();

        Assert.Same(first, second);
        Assert.Equal(3, DiscountSchemeLoadTelemetry.Current?.SqlCommandCount);
        DiscountSchemeLoadTelemetry.End();
    }
}
