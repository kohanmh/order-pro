using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Domain.Documents;

public sealed class PurchaseReceipt : Entity
{
    private readonly List<PurchaseReceiptLine> _lines = [];

    private PurchaseReceipt()
    {
    }

    private PurchaseReceipt(
        Guid id,
        string receiptNumber,
        Guid warehouseId,
        Guid vendorBranchId,
        string supplierDocumentNumber,
        DateTime receivedAtUtc,
        Guid createdBy)
        : base(id)
    {
        ReceiptNumber = receiptNumber;
        WarehouseId = warehouseId;
        VendorBranchId = vendorBranchId;
        SupplierDocumentNumber = supplierDocumentNumber;
        ReceivedAtUtc = receivedAtUtc;
        CreatedBy = createdBy;
        CreatedAtUtc = receivedAtUtc;
    }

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

        return new PurchaseReceipt(
            Guid.NewGuid(),
            receiptNumber.Value,
            warehouseId,
            vendorBranchId,
            (supplierDocument ?? string.Empty).Trim(),
            receivedAt,
            creator);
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

    private PurchaseReceiptLine(
        Guid id,
        Guid receiptId,
        Guid productId,
        decimal quantity,
        string lotNumber,
        DateOnly? manufacturedAt,
        DateOnly? expiresAt,
        decimal unitCost)
        : base(id)
    {
        ReceiptId = receiptId;
        ProductId = productId;
        Quantity = quantity;
        LotNumber = lotNumber;
        ManufacturedAt = manufacturedAt;
        ExpiresAt = expiresAt;
        UnitCost = unitCost;
    }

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

        return new PurchaseReceiptLine(
            Guid.NewGuid(),
            receiptId,
            productId,
            amount.Value,
            number.Value,
            manufacturedAt,
            expiresAt,
            InventoryQuantity.Money(unitCost));
    }
}

public sealed class InventoryOperation : Entity
{
    private InventoryOperation()
    {
    }

    private InventoryOperation(
        Guid id,
        string operation,
        string idempotencyKey,
        string requestFingerprint,
        Guid resourceId,
        DateTime createdAtUtc)
        : base(id)
    {
        Operation = operation;
        IdempotencyKey = idempotencyKey;
        RequestFingerprint = requestFingerprint;
        ResourceId = resourceId;
        CreatedAtUtc = createdAtUtc;
    }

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

        return new InventoryOperation(
            Guid.NewGuid(),
            operationText.Value,
            idempotencyKey.Value,
            requestFingerprint.Value,
            resourceId,
            now);
    }
}
