using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.ReserveDiscounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.TransitionDiscountReservation;

public sealed record TransitionDiscountReservationCommand(
    Guid ReservationId,
    string IdempotencyKey,
    bool Commit) : ICommand<DiscountReservationResponse>;
