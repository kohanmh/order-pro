using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Promotions.Commands.UpdatePromotion;

public sealed record UpdatePromotionCommand(
    Guid Id,
    string Code,
    string ValueKind,
    decimal Value,
    decimal MinimumAmount,
    int UsageLimit,
    decimal Budget,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    bool IsActive,
    string IdempotencyKey,
    string RowVersion) : ICommand;
