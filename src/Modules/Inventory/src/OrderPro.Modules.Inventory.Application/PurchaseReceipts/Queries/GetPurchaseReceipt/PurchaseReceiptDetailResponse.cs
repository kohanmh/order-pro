namespace OrderPro.Modules.Inventory.Application.PurchaseReceipts.Queries.GetPurchaseReceipt;

public sealed record PurchaseReceiptLineResponse(
    Guid Id,
    Guid ProductId,
    decimal Quantity,
    string LotNumber,
    DateOnly? ManufacturedAt,
    DateOnly? ExpiresAt,
    decimal UnitCost,
    PurchaseReceiptNamedRef? Product = null);

public sealed record PurchaseReceiptDetailResponse(
    PurchaseReceiptResponse Header,
    IReadOnlyList<PurchaseReceiptLineResponse> Lines);
