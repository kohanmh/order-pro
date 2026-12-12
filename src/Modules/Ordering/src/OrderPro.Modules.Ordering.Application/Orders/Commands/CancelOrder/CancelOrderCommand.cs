namespace OrderPro.Modules.Ordering.Application.Orders.Commands.CancelOrder;

public sealed record CancelOrderCommand(Guid OrderId, string Reason) : ICommand;
