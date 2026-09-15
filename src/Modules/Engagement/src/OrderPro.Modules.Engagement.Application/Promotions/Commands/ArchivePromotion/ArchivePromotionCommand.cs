using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Promotions.Commands.ArchivePromotion;

public sealed record ArchivePromotionCommand(
    Guid Id,
    string RowVersion,
    string IdempotencyKey) : ICommand;
