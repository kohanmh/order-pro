
using OrderPro.Modules.Ordering.Domain.ReturnItems;
using OrderPro.Modules.Ordering.Domain.ReturnReceipts;
using OrderPro.Modules.Ordering.Domain.ReturnRequests;

namespace OrderPro.Modules.Ordering.Domain.ReturnReceipts.ReturnReceiptLines;

public sealed class ReturnReceiptLine : AggregateRoot
{
    private ReturnReceiptLine()
    {
    }
    private ReturnReceiptLine(
        Guid id,
        Guid returnReceiptId,
        Guid returnItemId,
        int quantity,
        ReturnItemCondition condition,
        Guid originalLotId,
        Guid receivedLotId,
        string notes) : base(id)
    {
        ReturnReceiptId = returnReceiptId;
        ReturnItemId = returnItemId;
        Quantity = quantity;
        InspectedCondition = condition;
        OriginalLotId = originalLotId;
        ReceivedLotId = receivedLotId;
        Notes = (notes ?? string.Empty).Trim();
    }

    public Guid ReturnReceiptId { get; private set; }
    public Guid ReturnItemId { get; private set; }
    public int Quantity { get; private set; }
    public ReturnItemCondition InspectedCondition { get; private set; }
    public Guid OriginalLotId { get; private set; }
    public Guid ReceivedLotId { get; private set; }
    public string Notes { get; private set; } = null!;

    public ReturnReceipt ReturnReceipt { get; private set; } = null!;
    public ReturnItem ReturnItem { get; private set; } = null!;

    public static Result<ReturnReceiptLine> Create(
        Guid returnReceiptId,
        Guid returnItemId,
        int quantity,
        ReturnItemCondition condition,
        Guid originalLotId,
        Guid receivedLotId,
        string notes)
    {
        if (quantity <= 0)
        {
            return Result.Failure<ReturnReceiptLine>(ReturnErrors.InvalidQuantity);
        }

        return new ReturnReceiptLine(
            Guid.NewGuid(),
            returnReceiptId,
            returnItemId,
            quantity,
            condition,
            originalLotId,
            receivedLotId,
            notes);
    }
}
