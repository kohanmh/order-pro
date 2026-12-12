namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.ReverseCommittedOrderItem;

public sealed record ReverseCommittedOrderItemCommand(Guid OrderItemId) : ICommand;
