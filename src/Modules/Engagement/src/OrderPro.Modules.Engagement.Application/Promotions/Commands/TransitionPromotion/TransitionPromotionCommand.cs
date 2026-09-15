using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Engagement.Application.Promotions.Commands.ReservePromotion;

namespace OrderPro.Modules.Engagement.Application.Promotions.Commands.TransitionPromotion;

public sealed record TransitionPromotionCommand(
    Guid ReservationId,
    string IdempotencyKey,
    bool Commit) : ICommand<PromotionReservationResponse>;
