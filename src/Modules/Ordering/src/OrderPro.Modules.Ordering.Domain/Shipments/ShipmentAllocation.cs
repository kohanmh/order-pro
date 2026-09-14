using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Domain.Shipments;

public sealed class ShipmentAllocation : Entity
{
    private ShipmentAllocation()
    {
    }

    public Guid Id { get; private set; }
    public Guid ShipmentItemId { get; private set; }
    public Guid ReservationId { get; private set; }
    public decimal Quantity { get; private set; }
    public string LotNumberSnapshot { get; private set; } = null!;
    public DateOnly? ExpiresAtSnapshot { get; private set; }
    public long UnitCostMinorUnitsSnapshot { get; private set; }
    public DateTime? CommittedAtUtc { get; private set; }

    public ShipmentItem ShipmentItem { get; private set; } = null!;

    public static Result<ShipmentAllocation> Create(
        Guid shipmentItemId,
        Guid reservationId,
        decimal quantity,
        string lot,
        DateOnly? expires,
        long unitCost)
    {
        if (quantity <= 0)
        {
            return Result.Failure<ShipmentAllocation>(ShipmentErrors.InvalidQuantity);
        }

        if (unitCost < 0)
        {
            return Result.Failure<ShipmentAllocation>(ShipmentErrors.NegativeCost);
        }

        Result<string> lotNumber = OrderingText.Required(lot, 100, ShipmentErrors.InvalidText);
        if (lotNumber.IsFailure)
        {
            return Result.Failure<ShipmentAllocation>(lotNumber.Error);
        }

        return new ShipmentAllocation
        {
            Id = Guid.NewGuid(),
            ShipmentItemId = shipmentItemId,
            ReservationId = reservationId,
            Quantity = quantity,
            LotNumberSnapshot = lotNumber.Value,
            ExpiresAtSnapshot = expires,
            UnitCostMinorUnitsSnapshot = unitCost
        };
    }

    public void Commit(DateTime now) => CommittedAtUtc ??= now;
}
