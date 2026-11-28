
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.ReturnRequests;

namespace OrderPro.Modules.Ordering.Domain.ReturnReceipts;

public sealed class ReturnReceipt : AggregateRoot
{
    private ReturnReceipt()
    {
    }

    private ReturnReceipt(
        Guid id,
        string receiptNumber,
        Guid returnRequestId,
        Guid warehouseId,
        Guid receivedBy,
        DateTime receivedAtUtc)
        : base(id)
    {
        ReceiptNumber = receiptNumber;
        ReturnRequestId = returnRequestId;
        WarehouseId = warehouseId;
        ReceivedBy = receivedBy;
        ReceivedAtUtc = receivedAtUtc;
    }

    public string ReceiptNumber { get; private set; } = null!;
    public Guid ReturnRequestId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid ReceivedBy { get; private set; }
    public DateTime ReceivedAtUtc { get; private set; }

    public ReturnRequest ReturnRequest { get; private set; } = null!;

    public static Result<ReturnReceipt> Create(
        string number,
        Guid returnRequestId,
        Guid warehouseId,
        Guid actorId,
        DateTime now)
    {
        Result<string> receiptNumber = OrderingText.Required(number, 60, ReturnErrors.InvalidReceiptText);
        if (receiptNumber.IsFailure)
        {
            return Result.Failure<ReturnReceipt>(receiptNumber.Error);
        }

        return new ReturnReceipt(
            Guid.NewGuid(),
            receiptNumber.Value.ToUpperInvariant(),
            returnRequestId,
            warehouseId,
            actorId,
            now);
    }
}
