namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.CommitOrderItemReservations;

public sealed record CommitOrderItemReservationsCommand(Guid OrderItemId) : ICommand<int>;
