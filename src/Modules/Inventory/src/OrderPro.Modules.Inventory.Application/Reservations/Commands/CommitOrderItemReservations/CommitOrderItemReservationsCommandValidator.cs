namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.CommitOrderItemReservations;

internal sealed class CommitOrderItemReservationsCommandValidator
    : AbstractValidator<CommitOrderItemReservationsCommand>
{
    public CommitOrderItemReservationsCommandValidator() => RuleFor(x => x.OrderItemId).NotEmpty();
}
