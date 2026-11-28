
using OrderPro.Modules.Ordering.Domain.ProductSubstitutions;
using OrderPro.Modules.Ordering.Domain.Shipments;

namespace OrderPro.Modules.Ordering.Domain.Shipments.ShipmentItems;

public sealed class ShipmentItem : AggregateRoot
{
    private ShipmentItem()
    {
    }

    private ShipmentItem(
        Guid id,
        Guid shipmentId,
        Guid orderLineId,
        Guid? substitutionId,
        int quantity)
        : base(id)
    {
        ShipmentId = shipmentId;
        OrderLineId = orderLineId;
        SubstitutionId = substitutionId;
        Quantity = quantity;
    }

    public Guid ShipmentId { get; private set; }
    public Guid OrderLineId { get; private set; }
    public Guid? SubstitutionId { get; private set; }
    public int Quantity { get; private set; }
    public int DeliveredQuantity { get; private set; }
    public int ShortQuantity { get; private set; }
    public int DamagedQuantity { get; private set; }

    public Shipment Shipment { get; private set; } = null!;
    public ProductSubstitution? Substitution { get; private set; }

    public static Result<ShipmentItem> Create(
        Guid shipmentId,
        Guid orderLineId,
        Guid? substitutionId,
        int quantity)
    {
        if (quantity <= 0)
        {
            return Result.Failure<ShipmentItem>(ShipmentErrors.InvalidQuantity);
        }

        return new ShipmentItem(Guid.NewGuid(), shipmentId, orderLineId, substitutionId, quantity);
    }

    public Result RecordOutcome(int delivered, int shortQuantity, int damaged)
    {
        if (delivered < 0 || shortQuantity < 0 || damaged < 0)
        {
            return Result.Failure(ShipmentErrors.OutcomeInconsistent);
        }

        if (delivered + shortQuantity != Quantity || damaged > delivered)
        {
            return Result.Failure(ShipmentErrors.OutcomeInconsistent);
        }

        if (DeliveredQuantity + ShortQuantity > 0)
        {
            if (DeliveredQuantity != delivered || ShortQuantity != shortQuantity || DamagedQuantity != damaged)
            {
                return Result.Failure(ShipmentErrors.OutcomeAlreadyRecorded);
            }

            return Result.Success();
        }

        DeliveredQuantity = delivered;
        ShortQuantity = shortQuantity;
        DamagedQuantity = damaged;
        return Result.Success();
    }
}
