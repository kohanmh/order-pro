
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.Modules.Ordering.Domain.Shipments.ShipmentItems;

namespace OrderPro.Modules.Ordering.Domain.Shipments.ShipmentAllocations;

public sealed class ShipmentAllocation : AggregateRoot
{
    private ShipmentAllocation()
    {
    }

    private ShipmentAllocation(
        Guid id,
        Guid shipmentItemId,
        Guid reservationId,
        decimal quantity,
        string lotNumberSnapshot,
        DateOnly? expiresAtSnapshot,
        long unitCostMinorUnitsSnapshot)
        : base(id)
    {
        ShipmentItemId = shipmentItemId;
        ReservationId = reservationId;
        Quantity = quantity;
        LotNumberSnapshot = lotNumberSnapshot;
        ExpiresAtSnapshot = expiresAtSnapshot;
        UnitCostMinorUnitsSnapshot = unitCostMinorUnitsSnapshot;
    }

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

        return new ShipmentAllocation(
            Guid.NewGuid(),
            shipmentItemId,
            reservationId,
            quantity,
            lotNumber.Value,
            expires,
            unitCost);
    }

    public void Commit(DateTime now) => CommittedAtUtc ??= now;
}
