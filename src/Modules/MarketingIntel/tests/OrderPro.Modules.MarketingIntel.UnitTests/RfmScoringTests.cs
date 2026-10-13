using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.UnitTests;

public sealed class RfmScoringTests
{
    [Fact]
    public void RecencyDays_without_order_is_366()
    {
        var now = new DateTime(2026, 10, 13, 0, 0, 0, DateTimeKind.Utc);
        Assert.Equal(366, RfmScoring.RecencyDays(null, now));
        Assert.Equal(10, RfmScoring.RecencyDays(now.AddDays(-10), now));
    }

    [Theory]
    [InlineData(5, 5, 5, 4, "Champions")]
    [InlineData(3, 5, 2, 6, "Loyal")]
    [InlineData(2, 3, 2, 4, "AtRisk")]
    [InlineData(1, 1, 1, 2, "Hibernating")]
    [InlineData(3, 2, 5, 3, "BigSpenders")]
    [InlineData(3, 2, 3, 3, "Potential")]
    [InlineData(5, 1, 1, 1, "New")]
    public void SegmentLabel_matches_python_labels(
        int r,
        int f,
        int m,
        int frequency,
        string expected)
    {
        Assert.Equal(expected, RfmScoring.SegmentLabel(r, f, m, frequency));
    }

    [Fact]
    public void Compute_converts_minor_units_and_assigns_quintiles()
    {
        var now = new DateTime(2026, 10, 13, 12, 0, 0, DateTimeKind.Utc);
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        IReadOnlyList<CustomerRfm> rows = RfmScoring.Compute(
            [
                new RfmOrderStat(a, Guid.NewGuid(), 1, 10_000, now.AddDays(-5)),
                new RfmOrderStat(b, null, 10, 500_000, now.AddDays(-200))
            ],
            now);

        Assert.Equal(2, rows.Count);
        CustomerRfm recent = rows.Single(item => item.CustomerId == a);
        Assert.Equal(5, recent.RecencyDays);
        Assert.Equal(100m, recent.Monetary);
        Assert.Equal("New", recent.SegmentLabel);
        CustomerRfm heavy = rows.Single(item => item.CustomerId == b);
        Assert.Equal(5000m, heavy.Monetary);
        Assert.True(heavy.FScore >= recent.FScore);
        Assert.True(heavy.MScore >= recent.MScore);
        Assert.Equal("AtRisk", heavy.SegmentLabel);
    }
}
