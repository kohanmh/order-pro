namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed record LadderProgress(
    bool ShowProgress,
    bool IsActive,
    string Metric,
    long CountedQuantity,
    string UnitLabel,
    long? TargetQuantity,
    string TargetLabel,
    long RemainingQuantity,
    int ProgressPercent,
    string ActiveLabel,
    /// <summary>Next-tier reward text (e.g. "۸٪"); empty when there is no further step.</summary>
    string TargetReward = "");
