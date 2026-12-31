using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.TransitionDiscountReservation;

internal sealed class TransitionDiscountReservationCommandValidator
    : AbstractValidator<TransitionDiscountReservationCommand>
{
    public TransitionDiscountReservationCommandValidator()
    {
        RuleFor(x => x.ReservationId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
