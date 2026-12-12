namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.ReleaseOrderItemReservations;

internal sealed class ReleaseOrderItemReservationsCommandValidator
    : AbstractValidator<ReleaseOrderItemReservationsCommand>
{
    public ReleaseOrderItemReservationsCommandValidator() => RuleFor(x => x.OrderItemId).NotEmpty();
}
