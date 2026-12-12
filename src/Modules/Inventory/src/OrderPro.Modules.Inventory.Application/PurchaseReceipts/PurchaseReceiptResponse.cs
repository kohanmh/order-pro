namespace OrderPro.Modules.Inventory.Application.PurchaseReceipts;

public sealed record PurchaseReceiptNamedRef(Guid Id, string Name);

public sealed record PurchaseReceiptResponse(
    Guid Id,
    string ReceiptNumber,
    Guid WarehouseId,
    Guid VendorBranchId,
    string Status,
    DateTime ReceivedAtUtc,
    DateTime? PostedAtUtc,
    int LineCount,
    string RowVersion,
    bool Replayed,
    PurchaseReceiptNamedRef? Warehouse = null,
    PurchaseReceiptNamedRef? VendorBranch = null);
