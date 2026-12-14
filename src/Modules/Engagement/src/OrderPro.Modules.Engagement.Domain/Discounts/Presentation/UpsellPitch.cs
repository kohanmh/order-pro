namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed record UpsellPitch(
    Guid ProductId,
    string ProductName,
    int UsualQuantity,
    int TargetQuantity,
    int AdditionalQuantity,
    string CurrentReward,
    string TargetReward,
    long EstimatedSavingMinorUnits,
    DateTime ExpiresAtUtc);
