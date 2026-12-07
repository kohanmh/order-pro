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
    IReadOnlyList<Guid> CategoryIds);
