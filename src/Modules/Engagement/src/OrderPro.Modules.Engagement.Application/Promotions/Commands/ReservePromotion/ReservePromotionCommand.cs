using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Promotions.Commands.ReservePromotion;

public sealed record ReservePromotionCommand(
    string Code,
    decimal Subtotal,
    string IdempotencyKey,
    Guid? OrderId,
    Guid? CustomerId) : ICommand<PromotionReservationResponse>;

public sealed record PromotionReservationResponse(
    Guid ReservationId,
    Guid PromotionId,
    decimal Amount,
    string State);
