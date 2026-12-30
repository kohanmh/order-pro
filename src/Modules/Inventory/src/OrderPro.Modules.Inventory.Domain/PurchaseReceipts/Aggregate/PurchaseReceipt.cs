using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Domain.PurchaseReceipts;

public sealed class PurchaseReceipt : AggregateRoot<Guid>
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

        Result<string> receiptNumber = InventoryDocumentNumber.Normalize(number);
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
}
