namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.ReverseCommittedOrderItem;

internal sealed class ReverseCommittedOrderItemCommandValidator
    : AbstractValidator<ReverseCommittedOrderItemCommand>
{
    public ReverseCommittedOrderItemCommandValidator() => RuleFor(x => x.OrderItemId).NotEmpty();
}
