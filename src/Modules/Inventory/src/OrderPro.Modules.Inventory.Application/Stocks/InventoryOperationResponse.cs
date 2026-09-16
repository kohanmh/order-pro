namespace OrderPro.Modules.Inventory.Application.Stocks;

public sealed record InventoryOperationResponse(Guid Id, string Operation, bool IsReplay);
