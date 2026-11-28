using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.Domain.Documents;

public static class InventoryDocumentErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("InventoryDocuments.IdentifiersRequired", "Document identifiers are required");

    public static readonly Error InvalidNumber =
        Error.Problem("InventoryDocuments.InvalidNumber", "Document number is invalid");

    public static readonly Error InvalidQuantity =
        Error.Problem("InventoryDocuments.InvalidQuantity", "Quantity is invalid");

    public static readonly Error InvalidCost =
        Error.Problem("InventoryDocuments.InvalidCost", "Unit cost cannot be negative");

    public static readonly Error WarehousesMustDiffer =
        Error.Problem("StockTransfers.WarehousesMustDiffer", "Warehouses must differ");

    public static readonly Error ReceiptNotDraft =
        Error.Problem("PurchaseReceipts.NotDraft", "receipt_not_draft");

    public static readonly Error PostedReceiptImmutable =
        Error.Problem("PurchaseReceipts.PostedImmutable", "posted_receipt_is_immutable");

    public static readonly Error TransferNotDraft =
        Error.Problem("StockTransfers.NotDraft", "transfer_not_draft");

    public static readonly Error TransferNotInTransit =
        Error.Problem("StockTransfers.NotInTransit", "transfer_not_in_transit");

    public static readonly Error OnlyDraftCanCancel =
        Error.Problem("StockTransfers.OnlyDraftCanCancel", "only_draft_transfer_can_cancel");

    public static readonly Error CountLineAlreadyPosted =
        Error.Problem("CycleCounts.LineAlreadyPosted", "count_line_already_posted");

    public static Error CycleCountLineNotFound(Guid lineId) =>
        Error.NotFound("CycleCounts.LineNotFound", $"The cycle count line with the identifier {lineId} was not found");

    public static readonly Error InvalidFingerprint =
        Error.Problem("InventoryOperations.InvalidFingerprint", "Request fingerprint must contain exactly 64 characters");

    public static readonly Error InvalidOperationText =
        Error.Problem("InventoryOperations.InvalidText", "Workflow receipt value is invalid");

    public static Error ReceiptNotFound(Guid receiptId) =>
        Error.NotFound("PurchaseReceipts.NotFound", $"The purchase receipt with the identifier {receiptId} was not found");

    public static Error TransferNotFound(Guid transferId) =>
        Error.NotFound("StockTransfers.NotFound", $"The transfer with the identifier {transferId} was not found");

    public static Error CycleCountNotFound(Guid cycleCountId) =>
        Error.NotFound("CycleCounts.NotFound", $"The cycle count with the identifier {cycleCountId} was not found");

    public static readonly Error InvalidLineCount =
        Error.Problem("InventoryDocuments.InvalidLineCount", "Document requires a valid number of lines.");

    public static readonly Error SourceStockNotFound =
        Error.NotFound("StockTransfers.SourceStockNotFound", "Source stock was not found.");

    public static readonly Error TransferLotWrongWarehouse =
        Error.Problem("StockTransfers.LotWrongWarehouse", "transfer_lot_wrong_source_warehouse");

    public static readonly Error CountLotWrongWarehouse =
        Error.Problem("CycleCounts.LotWrongWarehouse", "count_lot_wrong_warehouse");

    public static readonly Error WarehouseVendorBranchMismatch =
        Error.Problem("PurchaseReceipts.WarehouseVendorBranchMismatch", "receipt_vendor_branch_must_match_warehouse");

    public static readonly Error TransferLotProductMismatch =
        Error.Problem("StockTransfers.LotProductMismatch", "transfer_lot_product_mismatch");

    public static readonly Error TransferLotNotSellable =
        Error.Problem("StockTransfers.LotNotSellable", "transfer_lot_not_sellable");
}
