
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.ReturnRequests;

namespace OrderPro.Modules.Ordering.Domain.ReturnItems;

public sealed class ReturnItem : AggregateRoot
{
    private ReturnItem()
    {
    }

    private ReturnItem(
        Guid id,
        Guid returnRequestId,
        Guid orderLineId,
        int quantity,
        ReturnItemCondition condition,
        ReturnResolution resolution,
        string lotNumber,
        string notes)
        : base(id)
    {
        ReturnRequestId = returnRequestId;
        OrderLineId = orderLineId;
        Quantity = quantity;
        Condition = condition;
        Resolution = resolution;
        LotNumber = lotNumber;
        Notes = notes;
    }

    public Guid ReturnRequestId { get; private set; }
    public Guid OrderLineId { get; private set; }
    public int Quantity { get; private set; }
    public int ReceivedQuantity { get; private set; }
    public ReturnItemCondition Condition { get; private set; }
    public ReturnResolution Resolution { get; private set; }
    public string LotNumber { get; private set; } = null!;
    public string Notes { get; private set; } = null!;

    public ReturnRequest ReturnRequest { get; private set; } = null!;

    public static Result<ReturnItem> Create(
        Guid returnRequestId,
        Guid orderLineId,
        int quantity,
        ReturnItemCondition condition,
        ReturnResolution resolution,
        string lot,
        string notes)
    {
        if (quantity <= 0)
        {
            return Result.Failure<ReturnItem>(ReturnErrors.InvalidQuantity);
        }

        Result<string> lotNumber = OrderingText.Optional(lot, 100, ReturnErrors.TextTooLong);
        if (lotNumber.IsFailure)
        {
            return Result.Failure<ReturnItem>(lotNumber.Error);
        }

        Result<string> noteText = OrderingText.Optional(notes, 1000, ReturnErrors.TextTooLong);
        if (noteText.IsFailure)
        {
            return Result.Failure<ReturnItem>(noteText.Error);
        }

        return new ReturnItem(
            Guid.NewGuid(),
            returnRequestId,
            orderLineId,
            quantity,
            condition,
            resolution,
            lotNumber.Value,
            noteText.Value);
    }

    public Result Receive(int quantity)
    {
        if (quantity <= 0)
        {
            return Result.Failure(ReturnErrors.InvalidQuantity);
        }

        if (ReceivedQuantity + quantity > Quantity)
        {
            return Result.Failure(ReturnErrors.ReceiptExceedsRequested);
        }

        ReceivedQuantity += quantity;
        return Result.Success();
    }
}
