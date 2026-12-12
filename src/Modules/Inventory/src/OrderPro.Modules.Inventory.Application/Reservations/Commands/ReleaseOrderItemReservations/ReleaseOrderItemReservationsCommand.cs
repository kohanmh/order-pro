namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.ReleaseOrderItemReservations;

public sealed record ReleaseOrderItemReservationsCommand(Guid OrderItemId) : ICommand<int>;
