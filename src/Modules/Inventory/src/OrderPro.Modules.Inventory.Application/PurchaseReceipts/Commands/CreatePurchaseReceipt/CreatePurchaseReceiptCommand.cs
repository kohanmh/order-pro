namespace OrderPro.Modules.Inventory.Application.PurchaseReceipts.Commands.CreatePurchaseReceipt;

public sealed record CreatePurchaseReceiptCommand(
    Guid ActorUserId,
    string ReceiptNumber,
    Guid WarehouseId,
    Guid VendorBranchId,
    string SupplierDocumentNumber,
    DateTime ReceivedAtUtc,
    IReadOnlyList<PurchaseReceiptLineRequest> Lines,
    string IdempotencyKey) : ICommand<PurchaseReceiptResponse>;
