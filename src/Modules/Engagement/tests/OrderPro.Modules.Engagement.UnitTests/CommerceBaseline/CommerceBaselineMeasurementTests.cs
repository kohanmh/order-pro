using System.Diagnostics;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.UnitTests.CommerceBaseline;

public sealed class CommerceBaselineMeasurementTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(25)]
    [InlineData(100)]
    [InlineData(101)]
    public void Engine_evaluation_count_and_in_process_time_are_recorded_for_cart_sizes(int lineCount)
    {
        Discount scheme = Discount.Create(
            "MEASURE",
            "MEASURE",
            DiscountCategory.Cart,
            PromotionValueKind.Percent,
            10m,
            0m,
            0m,
            0,
            false,
            false,
            1,
            0,
            null,
            null,
            CommerceBaselineFixtures.ClockUtc).Value;
        DiscountCandidate candidate = new(
            scheme,
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            []);
        DiscountLine[] lines =
        [
            .. Enumerable.Range(0, lineCount).Select(index => new DiscountLine(
                Guid.Parse($"60000000-0000-4000-8000-{index + 1:D12}"),
                Guid.Parse($"61000000-0000-4000-8000-{index + 1:D12}"),
                null,
                12,
                1000,
                12,
                new HashSet<Guid>(),
                CommerceBaselineFixtures.BranchA1))
        ];
        DiscountAudience audience = new(
            CommerceBaselineFixtures.CustomerA,
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            null,
            []);

        DiscountEngine.Evaluate(lines, audience, [candidate], CommerceBaselineFixtures.ClockUtc);
        var watch = Stopwatch.StartNew();
        Result<DiscountEvaluation> result = DiscountEngine.Evaluate(
            lines,
            audience,
            [candidate],
            CommerceBaselineFixtures.ClockUtc);
        watch.Stop();

        Assert.True(result.IsSuccess);
        Assert.Equal(lineCount * 12_000L, result.Value.SubtotalMinorUnits);
        Assert.True(watch.Elapsed >= TimeSpan.Zero);
        Console.WriteLine(
            $"commerce-baseline engine lines={lineCount} evaluations=1 sql=not-measured warmup=1 elapsedMs={watch.Elapsed.TotalMilliseconds:F3} runtime=in-process-simulation");
    }
}
