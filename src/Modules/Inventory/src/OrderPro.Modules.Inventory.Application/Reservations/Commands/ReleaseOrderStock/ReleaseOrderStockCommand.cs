namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.ReleaseOrderStock;

public sealed record ReleaseOrderStockCommand(
    Guid OrderId,
    IReadOnlyList<Guid> OrderItemIds) : ICommand;
