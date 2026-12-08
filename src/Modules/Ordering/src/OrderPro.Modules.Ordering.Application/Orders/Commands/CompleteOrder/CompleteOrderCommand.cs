namespace OrderPro.Modules.Ordering.Application.Orders.Commands.CompleteOrder;

public sealed record CompleteOrderCommand(Guid OrderId) : ICommand;
