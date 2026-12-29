using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotions;

public sealed record GetPromotionsQuery() : IQuery<IReadOnlyList<PromotionDiscoveryResponse>>;

public sealed record LadderProgressResponse(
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
    string TargetReward = "");

public sealed record PromotionDiscoveryResponse(
    Guid Id,
    string Name,
    string Category,
    string Description,
    DateTime? EndsAtUtc,
    bool EndingSoon,
    LadderProgressResponse? Progress,
    string DiscountType,
    decimal DiscountValue,
    decimal DiscountPercent,
    decimal DiscountAmount,
    bool IsExclusive,
    decimal MinimumPurchaseAmount,
    int MinimumQuantity,
    decimal MaximumDiscountAmount,
    int MaximumDiscountedQuantity,
    DateTime? StartsAtUtc,
    bool AutoApply,
    string AutoApplyNote,
    IReadOnlyList<Guid> ProductIds,
    IReadOnlyList<Guid> CategoryIds,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<VolumeTierProgressResponse>? Tiers = null);

public sealed record VolumeTierProgressResponse(
    Guid TierId,
    int TierOrder,
    string CalculationBasis,
    decimal MinValue,
    decimal? MaxValue,
    decimal CurrentValue,
    decimal RemainingValue,
    int ProgressPercent,
    bool IsEligible,
    bool IsSelected,
    bool ExceededMaximum,
    string RewardText,
    string Status,
    IReadOnlyList<Guid> EligibleProductIds,
    int DistinctProductCount = 0,
    int? MinDistinctProducts = null,
    int? MaxDistinctProducts = null,
    int MissingDistinctProducts = 0,
    int ExcessDistinctProducts = 0,
    bool DistinctSatisfied = true,
    bool PurchaseSatisfied = true,
    int? DistinctProgressPercent = null,
    int? PurchaseProgressPercent = null);
