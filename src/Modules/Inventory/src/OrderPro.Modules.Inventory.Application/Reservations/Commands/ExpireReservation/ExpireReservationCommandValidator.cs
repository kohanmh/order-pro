using OrderPro.BuildingBlocks.Application.Validation;

namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.ExpireReservation;

internal sealed class ExpireReservationCommandValidator : AbstractValidator<ExpireReservationCommand>
{
    public ExpireReservationCommandValidator()
    {
        RuleFor(x => x.ReservationId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
        RuleFor(x => x.CorrelationId).NotEmpty();
    }
}
