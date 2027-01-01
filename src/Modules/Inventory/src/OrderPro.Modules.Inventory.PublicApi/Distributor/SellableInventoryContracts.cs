namespace OrderPro.Modules.Inventory.PublicApi;

public sealed record SellableInventoryItemRequest(
    Guid ProductId,
    Guid VendorId,
    Guid VendorBranchId,
    Guid VendorProductId,
    int RequestedQuantity);

public sealed record SellableInventoryRequest(
    Guid CustomerId,
    Guid StoreId,
    Guid? VisitorVendorBranchId,
    IReadOnlyList<SellableInventoryItemRequest> Items);

public sealed record SellableInventoryItemResult(
    Guid ProductId,
    Guid VendorBranchId,
    Guid WarehouseId,
    Guid StockId,
    decimal AvailableQuantity,
    bool IsOrderable,
    string? ReasonCode);
