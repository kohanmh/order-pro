using OrderPro.Modules.Ordering.Domain.ReturnRequests;

namespace OrderPro.Modules.Ordering.Domain.DriverLiabilities;

public sealed class DriverLiability : AggregateRoot<Guid>
{
    private DriverLiability()
    {
    }

    private DriverLiability(
        Guid id,
        Guid driverId,
        Guid routeId,
        Guid orderLineId,
        Guid productId,
        int quantity,
        long unitPrice,
        DriverLiabilityReason reason,
        string note,
        Guid actorId,
        DateTime now)
        : base(id)
    {
        DriverId = driverId;
        RouteId = routeId;
        OrderLineId = orderLineId;
        ProductId = productId;
        Quantity = quantity;
        UnitPriceMinorUnits = unitPrice;
        AmountMinorUnits = checked(unitPrice * quantity);
        Reason = reason;
        Note = (note ?? string.Empty).Trim();
        RecordedBy = actorId;
        CreatedAtUtc = now;
    }

    public Guid DriverId { get; private set; }
    public Guid RouteId { get; private set; }
    public Guid OrderLineId { get; private set; }
    public Guid ProductId { get; private set; }
    public int Quantity { get; private set; }
    public long UnitPriceMinorUnits { get; private set; }
    public long AmountMinorUnits { get; private set; }
    public DriverLiabilityReason Reason { get; private set; }
    public DriverLiabilityStatus Status { get; private set; }
    public string Note { get; private set; } = null!;
    public Guid RecordedBy { get; private set; }
    public Guid? ResolvedBy { get; private set; }
    public DateTime? ResolvedAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public static Result<DriverLiability> Record(
        Guid driverId,
        Guid routeId,
        Guid orderLineId,
        Guid productId,
        int quantity,
        long unitPrice,
        DriverLiabilityReason reason,
        string note,
        Guid actorId,
        DateTime now)
    {
        if (quantity <= 0)
        {
            return Result.Failure<DriverLiability>(ReturnErrors.InvalidQuantity);
        }

        if (unitPrice < 0)
        {
            return Result.Failure<DriverLiability>(ReturnErrors.NegativePrice);
        }

        return new DriverLiability(
            Guid.NewGuid(),
            driverId,
            routeId,
            orderLineId,
            productId,
            quantity,
            unitPrice,
            reason,
            note,
            actorId,
            now);
    }

    public Result Resolve(bool waive, Guid actorId, DateTime now)
    {
        if (Status != DriverLiabilityStatus.Open)
        {
            return Result.Failure(ReturnErrors.AlreadyResolved);
        }

        Status = waive ? DriverLiabilityStatus.Waived : DriverLiabilityStatus.Settled;
        ResolvedBy = actorId;
        ResolvedAtUtc = now;
        return Result.Success();
    }
}
