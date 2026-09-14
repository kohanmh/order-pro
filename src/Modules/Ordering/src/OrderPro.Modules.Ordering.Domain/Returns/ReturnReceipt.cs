using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Domain.Returns;

public sealed class ReturnReceipt : Entity
{
    private ReturnReceipt()
    {
    }

    public Guid Id { get; private set; }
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

        return new ReturnReceipt
        {
            Id = Guid.NewGuid(),
            ReceiptNumber = receiptNumber.Value.ToUpperInvariant(),
            ReturnRequestId = returnRequestId,
            WarehouseId = warehouseId,
            ReceivedBy = actorId,
            ReceivedAtUtc = now
        };
    }
}
