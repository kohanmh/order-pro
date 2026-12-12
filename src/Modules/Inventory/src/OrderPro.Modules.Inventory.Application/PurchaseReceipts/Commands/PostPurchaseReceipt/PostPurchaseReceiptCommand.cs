namespace OrderPro.Modules.Inventory.Application.PurchaseReceipts.Commands.PostPurchaseReceipt;

public sealed record PostPurchaseReceiptCommand(
    Guid ActorUserId,
    Guid ReceiptId,
    string RowVersion,
    string IdempotencyKey) : ICommand<PurchaseReceiptResponse>;
