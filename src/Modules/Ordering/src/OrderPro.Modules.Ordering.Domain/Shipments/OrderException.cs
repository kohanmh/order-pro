using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain.Orders;

namespace OrderPro.Modules.Ordering.Domain.Shipments;

public enum OrderExceptionType
{
    Shortage,
    Damage,
    Substitution
}

public enum OrderExceptionStatus
{
    Open,
    Resolved
}

#pragma warning disable CA1711, S2166 // The name intentionally preserves the source-domain ubiquitous language.
public sealed class OrderException : Entity
{
    private OrderException()
    {
    }

    public Guid Id { get; private set; }
    public Guid OrderLineId { get; private set; }
    public OrderExceptionType ExceptionType { get; private set; }
    public int Quantity { get; private set; }
    public OrderExceptionStatus Status { get; private set; }
    public string Description { get; private set; } = null!;
    public Guid? ResolvedBy { get; private set; }
    public DateTime? ResolvedAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public OrderLine OrderLine { get; private set; } = null!;

    public static Result<OrderException> Open(
        Guid orderLineId,
        OrderExceptionType type,
        int quantity,
        string description,
        DateTime now)
    {
        if (quantity <= 0)
        {
            return Result.Failure<OrderException>(ShipmentErrors.InvalidQuantity);
        }

        Result<string> text = OrderingText.Required(description, 1000, ShipmentErrors.InvalidText);
        if (text.IsFailure)
        {
            return Result.Failure<OrderException>(text.Error);
        }

        return new OrderException
        {
            Id = Guid.NewGuid(),
            OrderLineId = orderLineId,
            ExceptionType = type,
            Quantity = quantity,
            Description = text.Value,
            CreatedAtUtc = now
        };
    }

    public void Resolve(Guid actorId, DateTime now)
    {
        if (Status == OrderExceptionStatus.Resolved)
        {
            return;
        }

        Status = OrderExceptionStatus.Resolved;
        ResolvedBy = actorId;
        ResolvedAtUtc = now;
    }
}
#pragma warning restore CA1711, S2166
