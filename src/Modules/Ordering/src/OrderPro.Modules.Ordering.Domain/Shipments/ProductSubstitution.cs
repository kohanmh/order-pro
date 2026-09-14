using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain.Orders;

namespace OrderPro.Modules.Ordering.Domain.Shipments;

public enum SubstitutionStatus
{
    Proposed,
    Accepted,
    Rejected
}

public sealed class ProductSubstitution : Entity
{
    private ProductSubstitution()
    {
    }

    public Guid Id { get; private set; }
    public Guid OrderLineId { get; private set; }
    public Guid SubstituteProductId { get; private set; }
    public int Quantity { get; private set; }
    public long UnitPriceMinorUnits { get; private set; }
    public SubstitutionStatus Status { get; private set; }
    public string Reason { get; private set; } = null!;
    public Guid? ApprovedBy { get; private set; }
    public DateTime? DecidedAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public OrderLine OrderLine { get; private set; } = null!;

    public static Result<ProductSubstitution> Propose(
        Guid orderLineId,
        Guid productId,
        int quantity,
        long unitPrice,
        string reason,
        DateTime now)
    {
        if (quantity <= 0)
        {
            return Result.Failure<ProductSubstitution>(ShipmentErrors.InvalidQuantity);
        }

        if (unitPrice < 0)
        {
            return Result.Failure<ProductSubstitution>(ShipmentErrors.NegativePrice);
        }

        return new ProductSubstitution
        {
            Id = Guid.NewGuid(),
            OrderLineId = orderLineId,
            SubstituteProductId = productId,
            Quantity = quantity,
            UnitPriceMinorUnits = unitPrice,
            Reason = (reason ?? string.Empty).Trim(),
            CreatedAtUtc = now
        };
    }

    public Result Decide(bool accept, Guid actorId, DateTime now)
    {
        if (Status != SubstitutionStatus.Proposed)
        {
            return Result.Failure(ShipmentErrors.AlreadyDecided);
        }

        Status = accept ? SubstitutionStatus.Accepted : SubstitutionStatus.Rejected;
        ApprovedBy = actorId;
        DecidedAtUtc = now;
        return Result.Success();
    }
}
