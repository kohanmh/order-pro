namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.ReserveOrderStock;

public sealed record ReserveOrderStockItem(Guid ProductId, int Quantity, Guid OrderItemId, Guid? VendorBranchId);

public sealed record ReserveOrderStockCommand(
    Guid OrderId,
    IReadOnlyList<ReserveOrderStockItem> Items) : ICommand;
