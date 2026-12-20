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

    [Fact]
    public async Task Caller_scope_survives_awaited_loader_updates()
    {
        DiscountSchemeLoadTelemetry.End();
        DiscountSchemeLoadTelemetry.Begin();
        await Task.Yield();
        DiscountSchemeLoadTelemetry.Current!.AddSqlCommands(2);
        DiscountSchemeLoadTelemetry.Current.AddAudienceQueryMs(15);

        var snapshot = DiscountSchemeLoadTelemetry.Snapshot();
        DiscountSchemeLoadTelemetry.End();

        Assert.True(snapshot.Available);
        Assert.Equal(2, snapshot.SqlCommandCount);
        Assert.Equal(15, snapshot.AudienceQueryMs);
    }

    [Fact]
    public void Missing_scope_is_reported_as_unavailable_instead_of_fake_zeros()
    {
        DiscountSchemeLoadTelemetry.End();
        var snapshot = DiscountSchemeLoadTelemetry.Snapshot();
        Assert.False(snapshot.Available);
    }
}
