using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.ReserveDiscounts;

public sealed record ReserveDiscountsCommand(
    Guid OrderId,
    string IdempotencyKey,
    QuoteDiscountsInput Quote) : ICommand<DiscountReservationResponse>;

public sealed record DiscountReservationResponse(
    Guid ReservationId,
    Guid OrderId,
    string State,
    DateTime ExpiresAtUtc,
    bool Replayed,
    DiscountQuoteResponse Quote);
