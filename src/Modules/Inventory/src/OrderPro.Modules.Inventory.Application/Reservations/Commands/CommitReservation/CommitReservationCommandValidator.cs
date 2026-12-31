using OrderPro.BuildingBlocks.Application.Validation;

namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.CommitReservation;

internal sealed class CommitReservationCommandValidator : AbstractValidator<CommitReservationCommand>
{
    public CommitReservationCommandValidator()
    {
        RuleFor(x => x.ReservationId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
        RuleFor(x => x.CorrelationId).NotEmpty();
    }
}
