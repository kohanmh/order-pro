using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Promotions.Commands.CreatePromotion;

public sealed record CreatePromotionCommand(
    string Code,
    string ValueKind,
    decimal Value,
    decimal MinimumAmount,
    int UsageLimit,
    decimal Budget,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    bool IsActive,
    string IdempotencyKey) : ICommand<Guid>;
