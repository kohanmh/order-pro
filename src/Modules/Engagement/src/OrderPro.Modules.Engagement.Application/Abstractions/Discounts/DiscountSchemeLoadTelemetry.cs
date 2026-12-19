namespace OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

/// <summary>
/// Request-flow timings for discount loading. Parent totals must not add child
/// SQL times a second time.
/// </summary>
internal sealed class DiscountSchemeLoadTelemetry
{
    private static readonly AsyncLocal<DiscountSchemeLoadTelemetry?> CurrentValue = new();

    public static DiscountSchemeLoadTelemetry? Current => CurrentValue.Value;

    public int RequestedProductCount { get; set; }

    public int DistinctProductCount { get; set; }

    public int CandidateDiscountCount { get; set; }

    public int AudienceMatchedCount { get; set; }

    public int LoadedDiscountCount { get; set; }

    public int LoadedTierCount { get; set; }

    public int LoadedTargetCount { get; set; }

    public int SqlCommandCount { get; set; }

    public long CandidateQueryMs { get; set; }

    public long AudienceQueryMs { get; set; }

    public long AudienceCacheWaitMs { get; set; }

    public long TargetLoadMs { get; set; }

    public long TierLoadMs { get; set; }

    public bool AudienceCacheHit { get; set; }

    public bool AudienceCacheMiss { get; set; }

    public static DiscountSchemeLoadTelemetry Begin()
    {
        if (CurrentValue.Value is { } existing)
        {
            return existing;
        }

        var telemetry = new DiscountSchemeLoadTelemetry();
        CurrentValue.Value = telemetry;
        return telemetry;
    }

    public static DiscountSchemeLoadTelemetry Snapshot()
    {
        DiscountSchemeLoadTelemetry? current = CurrentValue.Value;
        if (current is null)
        {
            return new DiscountSchemeLoadTelemetry();
        }

        return new DiscountSchemeLoadTelemetry
        {
            RequestedProductCount = current.RequestedProductCount,
            DistinctProductCount = current.DistinctProductCount,
            CandidateDiscountCount = current.CandidateDiscountCount,
            AudienceMatchedCount = current.AudienceMatchedCount,
            LoadedDiscountCount = current.LoadedDiscountCount,
            LoadedTierCount = current.LoadedTierCount,
            LoadedTargetCount = current.LoadedTargetCount,
            SqlCommandCount = current.SqlCommandCount,
            CandidateQueryMs = current.CandidateQueryMs,
            AudienceQueryMs = current.AudienceQueryMs,
            AudienceCacheWaitMs = current.AudienceCacheWaitMs,
            TargetLoadMs = current.TargetLoadMs,
            TierLoadMs = current.TierLoadMs,
            AudienceCacheHit = current.AudienceCacheHit,
            AudienceCacheMiss = current.AudienceCacheMiss
        };
    }

    public static void End() => CurrentValue.Value = null;
}
