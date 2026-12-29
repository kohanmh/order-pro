using System.Threading;

namespace OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

/// <summary>
/// Request-flow timings for discount loading. Parent totals must not add child
/// SQL times a second time. Counters are thread-safe for parallel child work.
/// </summary>
internal sealed class DiscountSchemeLoadTelemetry
{
    private static readonly AsyncLocal<DiscountSchemeLoadTelemetry?> CurrentValue = new();

    private int sqlCommandCount;
    private int cacheHitCount;
    private int cacheMissCount;
    private int audienceRejectedCount;
    private int sqlBatchCount;
    private int maximumSqlParameterCount;
    private long candidateQueryMs;
    private long audienceQueryMs;
    private long audienceCacheWaitMs;
    private long targetLoadMs;
    private long tierLoadMs;

    public static DiscountSchemeLoadTelemetry? Current => CurrentValue.Value;

    public bool Available { get; private set; } = true;

    public int RequestedProductCount { get; set; }

    public int DistinctProductCount { get; set; }

    public int CandidateDiscountCount { get; set; }

    public int AudienceMatchedCount { get; set; }

    public int LoadedDiscountCount { get; set; }

    public int SkippedInvalidVolumeSchemeCount { get; set; }

    public HashSet<Guid> SkippedInvalidVolumeSchemeIds { get; } = [];

    public int LoadedTierCount { get; set; }

    public int LoadedTargetCount { get; set; }

    public int AllowedVendorCount { get; set; }

    public int AllowedBranchCount { get; set; }

    public string? EvaluationPurpose { get; set; }

    public int SqlCommandCount
    {
        get => Volatile.Read(ref sqlCommandCount);
        set => Volatile.Write(ref sqlCommandCount, value);
    }

    public int SqlBatchCount
    {
        get => Volatile.Read(ref sqlBatchCount);
        set => Volatile.Write(ref sqlBatchCount, value);
    }

    public int MaximumSqlParameterCount
    {
        get => Volatile.Read(ref maximumSqlParameterCount);
        set => Volatile.Write(ref maximumSqlParameterCount, value);
    }

    public int CacheHitCount
    {
        get => Volatile.Read(ref cacheHitCount);
        set => Volatile.Write(ref cacheHitCount, value);
    }

    public int CacheMissCount
    {
        get => Volatile.Read(ref cacheMissCount);
        set => Volatile.Write(ref cacheMissCount, value);
    }

    public int AudienceRejectedCount
    {
        get => Volatile.Read(ref audienceRejectedCount);
        set => Volatile.Write(ref audienceRejectedCount, value);
    }

    public long CandidateQueryMs
    {
        get => Interlocked.Read(ref candidateQueryMs);
        set => Interlocked.Exchange(ref candidateQueryMs, value);
    }

    public long AudienceQueryMs
    {
        get => Interlocked.Read(ref audienceQueryMs);
        set => Interlocked.Exchange(ref audienceQueryMs, value);
    }

    public long AudienceCacheWaitMs
    {
        get => Interlocked.Read(ref audienceCacheWaitMs);
        set => Interlocked.Exchange(ref audienceCacheWaitMs, value);
    }

    public long TargetLoadMs
    {
        get => Interlocked.Read(ref targetLoadMs);
        set => Interlocked.Exchange(ref targetLoadMs, value);
    }

    public long TierLoadMs
    {
        get => Interlocked.Read(ref tierLoadMs);
        set => Interlocked.Exchange(ref tierLoadMs, value);
    }

    public bool AudienceCacheHit { get; set; }

    public bool AudienceCacheMiss { get; set; }

    public Guid? AudienceMemoCustomerId { get; set; }

    public Dictionary<Guid, bool> AudienceMemo { get; } = [];

    public HashSet<Guid> AudienceMemoSeen { get; } = [];

    public void AddSqlCommands(int count = 1)
    {
        Interlocked.Add(ref sqlCommandCount, count);
        Interlocked.Increment(ref sqlBatchCount);
    }

    public void ObserveSqlParameters(int parameterCount)
    {
        int current;
        do
        {
            current = MaximumSqlParameterCount;
            if (parameterCount <= current)
            {
                return;
            }
        }
        while (Interlocked.CompareExchange(ref maximumSqlParameterCount, parameterCount, current) != current);
    }

    public void AddCacheHit() => Interlocked.Increment(ref cacheHitCount);

    public void AddCacheMiss() => Interlocked.Increment(ref cacheMissCount);

    public void AddAudienceRejected(int count) => Interlocked.Add(ref audienceRejectedCount, count);

    public void AddCandidateQueryMs(long ms) => Interlocked.Add(ref candidateQueryMs, ms);

    public void AddAudienceQueryMs(long ms) => Interlocked.Add(ref audienceQueryMs, ms);

    public void AddAudienceCacheWaitMs(long ms) => Interlocked.Add(ref audienceCacheWaitMs, ms);

    public void AddTargetLoadMs(long ms) => Interlocked.Add(ref targetLoadMs, ms);

    public void AddTierLoadMs(long ms) => Interlocked.Add(ref tierLoadMs, ms);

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
            return new DiscountSchemeLoadTelemetry { Available = false };
        }

        return new DiscountSchemeLoadTelemetry
        {
            Available = true,
            RequestedProductCount = current.RequestedProductCount,
            DistinctProductCount = current.DistinctProductCount,
            CandidateDiscountCount = current.CandidateDiscountCount,
            AudienceMatchedCount = current.AudienceMatchedCount,
            LoadedDiscountCount = current.LoadedDiscountCount,
            SkippedInvalidVolumeSchemeCount = current.SkippedInvalidVolumeSchemeCount,
            LoadedTierCount = current.LoadedTierCount,
            LoadedTargetCount = current.LoadedTargetCount,
            AllowedVendorCount = current.AllowedVendorCount,
            AllowedBranchCount = current.AllowedBranchCount,
            EvaluationPurpose = current.EvaluationPurpose,
            SqlCommandCount = current.SqlCommandCount,
            SqlBatchCount = current.SqlBatchCount,
            MaximumSqlParameterCount = current.MaximumSqlParameterCount,
            CacheHitCount = current.CacheHitCount,
            CacheMissCount = current.CacheMissCount,
            AudienceRejectedCount = current.AudienceRejectedCount,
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
