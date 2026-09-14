using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Domain.Returns;

public enum ReturnItemCondition
{
    Sellable,
    Damaged,
    Expired
}

public enum ReturnResolution
{
    Refund,
    Credit,
    Replacement,
    Reject
}

public sealed class ReturnItem : Entity
{
    private ReturnItem()
    {
    }

    public Guid Id { get; private set; }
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

        return new ReturnItem
        {
            Id = Guid.NewGuid(),
            ReturnRequestId = returnRequestId,
            OrderLineId = orderLineId,
            Quantity = quantity,
            Condition = condition,
            Resolution = resolution,
            LotNumber = lotNumber.Value,
            Notes = noteText.Value
        };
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
