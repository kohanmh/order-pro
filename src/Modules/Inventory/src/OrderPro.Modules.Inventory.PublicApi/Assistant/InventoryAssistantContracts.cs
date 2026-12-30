namespace OrderPro.Modules.Inventory.PublicApi;

public sealed record InventoryAssistantIncoming(IReadOnlyList<InventoryAssistantIncomingItem> Items, DateTime AsOfUtc);
public sealed record InventoryAssistantIncomingItem(Guid ProductId, decimal Quantity, DateTime ExpectedAtUtc);
public sealed record InventoryCustomerAvailability(Guid ProductId, Guid StoreId, decimal Available, int WarehouseCount);
public sealed record InventoryAssistantAvailability(Guid ProductId, decimal OnHand, decimal Reserved, decimal Quarantined, decimal Available, int WarehouseCount);
