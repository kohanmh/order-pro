namespace OrderPro.Modules.Inventory.Application.PurchaseReceipts;

public sealed record PurchaseReceiptLineRequest(
    Guid ProductId,
    decimal Quantity,
    string LotNumber,
    DateOnly? ManufacturedAt,
    DateOnly? ExpiresAt,
    decimal UnitCost);
