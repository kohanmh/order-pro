namespace OrderPro.Modules.Inventory.Domain.PurchaseReceipts;

public sealed class PurchaseReceiptLine : Entity<Guid>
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

        Result<string> number = InventoryDocumentNumber.Normalize(lotNumber);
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
