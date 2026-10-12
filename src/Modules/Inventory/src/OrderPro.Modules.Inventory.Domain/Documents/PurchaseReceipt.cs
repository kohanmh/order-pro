using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Domain.Documents;

public enum DocumentStatus
{
    Draft,
    Posted,
    Cancelled
}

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

public sealed class PurchaseReceipt : Entity
{
    private readonly List<PurchaseReceiptLine> _lines = [];

    private PurchaseReceipt()
    {
    }

    public Guid Id { get; private set; }
    public string ReceiptNumber { get; private set; } = string.Empty;
    public Guid WarehouseId { get; private set; }
    public Guid VendorBranchId { get; private set; }
    public DocumentStatus Status { get; private set; } = DocumentStatus.Draft;
    public string SupplierDocumentNumber { get; private set; } = string.Empty;
    public DateTime ReceivedAtUtc { get; private set; }
    public DateTime? PostedAtUtc { get; private set; }
    public Guid CreatedBy { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public Warehouse Warehouse { get; private set; } = null!;
    public IReadOnlyCollection<PurchaseReceiptLine> Lines => _lines.AsReadOnly();

    public static Result<PurchaseReceipt> Create(
        string number,
        Guid warehouseId,
        Guid vendorBranchId,
        string supplierDocument,
        DateTime receivedAt,
        Guid creator)
    {
        if (warehouseId == Guid.Empty || vendorBranchId == Guid.Empty || creator == Guid.Empty)
        {
            return Result.Failure<PurchaseReceipt>(InventoryDocumentErrors.IdentifiersRequired);
        }

        Result<string> receiptNumber = DocumentNumber(number);
        if (receiptNumber.IsFailure)
        {
            return Result.Failure<PurchaseReceipt>(receiptNumber.Error);
        }

        return new PurchaseReceipt
        {
            Id = Guid.NewGuid(),
            ReceiptNumber = receiptNumber.Value,
            WarehouseId = warehouseId,
            VendorBranchId = vendorBranchId,
            SupplierDocumentNumber = (supplierDocument ?? string.Empty).Trim(),
            ReceivedAtUtc = receivedAt,
            CreatedBy = creator,
            CreatedAtUtc = receivedAt
        };
    }

    public Result Post(DateTime now)
    {
        if (Status == DocumentStatus.Posted)
        {
            return Result.Success();
        }

        if (Status != DocumentStatus.Draft)
        {
            return Result.Failure(InventoryDocumentErrors.ReceiptNotDraft);
        }

        Status = DocumentStatus.Posted;
        PostedAtUtc = now;
        return Result.Success();
    }

    public Result Cancel()
    {
        if (Status == DocumentStatus.Posted)
        {
            return Result.Failure(InventoryDocumentErrors.PostedReceiptImmutable);
        }

        Status = DocumentStatus.Cancelled;
        return Result.Success();
    }

    internal static Result<string> DocumentNumber(string? value)
    {
        string text = (value ?? string.Empty).Trim().ToUpperInvariant();
        if (text.Length is 0 or > 60)
        {
            return Result.Failure<string>(InventoryDocumentErrors.InvalidNumber);
        }

        return text;
    }
}

public sealed class PurchaseReceiptLine : Entity
{
    private PurchaseReceiptLine()
    {
    }

    public Guid Id { get; private set; }
    public Guid ReceiptId { get; private set; }
    public Guid ProductId { get; private set; }
    public decimal Quantity { get; private set; }
    public string LotNumber { get; private set; } = string.Empty;
    public DateOnly? ManufacturedAt { get; private set; }
    public DateOnly? ExpiresAt { get; private set; }
    public decimal UnitCost { get; private set; }

    public PurchaseReceipt Receipt { get; private set; } = null!;

    public static Result<PurchaseReceiptLine> Create(
        Guid receiptId,
        Guid productId,
        decimal quantity,
        string lotNumber,
        DateOnly? manufacturedAt,
        DateOnly? expiresAt,
        decimal unitCost)
    {
        Result<decimal> amount = InventoryQuantity.Positive(quantity, InventoryDocumentErrors.InvalidQuantity);
        if (amount.IsFailure)
        {
            return Result.Failure<PurchaseReceiptLine>(amount.Error);
        }

        if (unitCost < 0)
        {
            return Result.Failure<PurchaseReceiptLine>(InventoryDocumentErrors.InvalidCost);
        }

        Result<string> number = PurchaseReceipt.DocumentNumber(lotNumber);
        if (number.IsFailure)
        {
            return Result.Failure<PurchaseReceiptLine>(number.Error);
        }

        return new PurchaseReceiptLine
        {
            Id = Guid.NewGuid(),
            ReceiptId = receiptId,
            ProductId = productId,
            Quantity = amount.Value,
            LotNumber = number.Value,
            ManufacturedAt = manufacturedAt,
            ExpiresAt = expiresAt,
            UnitCost = InventoryQuantity.Money(unitCost)
        };
    }
}

public sealed class InventoryOperation : Entity
{
    private InventoryOperation()
    {
    }

    public Guid Id { get; private set; }
    public string Operation { get; private set; } = string.Empty;
    public string IdempotencyKey { get; private set; } = string.Empty;
    public string RequestFingerprint { get; private set; } = string.Empty;
    public Guid ResourceId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<InventoryOperation> Create(
        string operation,
        string key,
        string fingerprint,
        Guid resourceId,
        DateTime now)
    {
        if (resourceId == Guid.Empty)
        {
            return Result.Failure<InventoryOperation>(InventoryDocumentErrors.IdentifiersRequired);
        }

        Result<string> operationText = InventoryText.Required(operation, 50, InventoryDocumentErrors.InvalidOperationText);
        if (operationText.IsFailure)
        {
            return Result.Failure<InventoryOperation>(operationText.Error);
        }

        Result<string> idempotencyKey = InventoryText.Required(key, 160, InventoryDocumentErrors.InvalidOperationText);
        if (idempotencyKey.IsFailure)
        {
            return Result.Failure<InventoryOperation>(idempotencyKey.Error);
        }

        Result<string> requestFingerprint = InventoryText.Required(fingerprint, 64, InventoryDocumentErrors.InvalidFingerprint);
        if (requestFingerprint.IsFailure || requestFingerprint.Value.Length != 64)
        {
            return Result.Failure<InventoryOperation>(InventoryDocumentErrors.InvalidFingerprint);
        }

        return new InventoryOperation
        {
            Id = Guid.NewGuid(),
            Operation = operationText.Value,
            IdempotencyKey = idempotencyKey.Value,
            RequestFingerprint = requestFingerprint.Value,
            ResourceId = resourceId,
            CreatedAtUtc = now
        };
    }
}
