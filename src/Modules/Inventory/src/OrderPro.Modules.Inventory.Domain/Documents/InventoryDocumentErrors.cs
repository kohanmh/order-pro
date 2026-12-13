namespace OrderPro.Modules.Inventory.Domain.Documents;

public static class InventoryDocumentErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("InventoryDocuments.IdentifiersRequired", "شناسه های سند الزامی هستند.");

    public static readonly Error InvalidNumber =
        Error.Problem("InventoryDocuments.InvalidNumber", "شماره سند نامعتبر است.");

    public static readonly Error InvalidQuantity =
        Error.Problem("InventoryDocuments.InvalidQuantity", "مقدار (Quantity) نامعتبر است.");

    public static readonly Error InvalidCost =
        Error.Problem("InventoryDocuments.InvalidCost", "بهای واحد نمی تواند منفی باشد.");

    public static readonly Error WarehousesMustDiffer =
        Error.Problem("StockTransfers.WarehousesMustDiffer", "انبارها باید متفاوت باشند.");

    public static readonly Error ReceiptNotDraft =
        Error.Problem("PurchaseReceipts.NotDraft", "رسید در وضعیت پیش نویس نیست.");

    public static readonly Error PostedReceiptImmutable =
        Error.Problem("PurchaseReceipts.PostedImmutable", "رسید ثبت شده غیرقابل تغییر است.");

    public static readonly Error TransferNotDraft =
        Error.Problem("StockTransfers.NotDraft", "انتقال در وضعیت پیش نویس نیست.");

    public static readonly Error TransferNotInTransit =
        Error.Problem("StockTransfers.NotInTransit", "انتقال در وضعیت در حال حمل نیست.");

    public static readonly Error OnlyDraftCanCancel =
        Error.Problem("StockTransfers.OnlyDraftCanCancel", "فقط انتقال در وضعیت پیش نویس قابل لغو است.");

    public static readonly Error CountLineAlreadyPosted =
        Error.Problem("CycleCounts.LineAlreadyPosted", "ردیف انبارگردانی قبلا ثبت شده است.");

    public static Error CycleCountLineNotFound(Guid lineId) =>
        Error.NotFound("CycleCounts.LineNotFound", $"ردیف انبارگردانی با شناسه {lineId} یافت نشد.");

    public static readonly Error InvalidFingerprint =
        Error.Problem("InventoryOperations.InvalidFingerprint", "اثر انگشت درخواست (Fingerprint) باید دقیقا ۶۴ کاراکتر باشد.");

    public static readonly Error InvalidOperationText =
        Error.Problem("InventoryOperations.InvalidText", "مقدار رسید گردش کار (Workflow) نامعتبر است.");

    public static Error ReceiptNotFound(Guid receiptId) =>
        Error.NotFound("PurchaseReceipts.NotFound", $"رسید خرید با شناسه {receiptId} یافت نشد.");

    public static Error TransferNotFound(Guid transferId) =>
        Error.NotFound("StockTransfers.NotFound", $"انتقال با شناسه {transferId} یافت نشد.");

    public static Error CycleCountNotFound(Guid cycleCountId) =>
        Error.NotFound("CycleCounts.NotFound", $"انبارگردانی با شناسه {cycleCountId} یافت نشد.");

    public static readonly Error InvalidLineCount =
        Error.Problem("InventoryDocuments.InvalidLineCount", "سند نیازمند تعداد معتبری از ردیف است.");

    public static readonly Error SourceStockNotFound =
        Error.NotFound("StockTransfers.SourceStockNotFound", "موجودی مبدا یافت نشد.");

    public static readonly Error TransferLotWrongWarehouse =
        Error.Problem("StockTransfers.LotWrongWarehouse", "محفظه (Lot) انتقال به انبار مبدا تعلق ندارد.");

    public static readonly Error CountLotWrongWarehouse =
        Error.Problem("CycleCounts.LotWrongWarehouse", "محفظه (Lot) انبارگردانی به این انبار تعلق ندارد.");

    public static readonly Error WarehouseVendorBranchMismatch =
        Error.Problem("PurchaseReceipts.WarehouseVendorBranchMismatch", "شعبه تامین کننده رسید باید با انبار مطابقت داشته باشد.");

    public static readonly Error TransferLotProductMismatch =
        Error.Problem("StockTransfers.LotProductMismatch", "محصول محفظه انتقال مطابقت ندارد.");

    public static readonly Error TransferLotNotSellable =
        Error.Problem("StockTransfers.LotNotSellable", "محفظه انتقال قابل فروش نیست.");
}