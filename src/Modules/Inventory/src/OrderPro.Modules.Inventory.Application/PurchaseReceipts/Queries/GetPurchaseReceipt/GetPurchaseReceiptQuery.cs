namespace OrderPro.Modules.Inventory.Application.PurchaseReceipts.Queries.GetPurchaseReceipt;

public sealed record GetPurchaseReceiptQuery(Guid ReceiptId) : IQuery<PurchaseReceiptDetailResponse>;
