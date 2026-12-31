using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.RouteSettlements;
using OrderPro.Modules.Ordering.Domain.Shipments.ShipmentItems;

namespace OrderPro.Modules.Ordering.Domain.RouteSettlements.RouteSettlementLines;

public sealed class RouteSettlementLine : Entity<Guid>
{
    private RouteSettlementLine()
    {
    }

    private RouteSettlementLine(Guid id) : base(id)
    {
    }

    public Guid RouteId { get; private set; }
    public Guid ShipmentItemId { get; private set; }
    public Guid OrderLineId { get; private set; }
    public int LoadedQuantity { get; private set; }
    public int DeliveredQuantity { get; private set; }
    public int CustomerDamagedQuantity { get; private set; }
    public int SellableReturnQuantity { get; private set; }
    public int DamagedReturnQuantity { get; private set; }
    public int RefusedQuantity { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public DeliveryRoute Route { get; private set; } = null!;
    public ShipmentItem ShipmentItem { get; private set; } = null!;

    public static Result<RouteSettlementLine> Record(
        Guid routeId,
        Guid shipmentItemId,
        Guid orderLineId,
        int loaded,
        RouteSettlementSplit split,
        int customerDamaged,
        DateTime now)
    {
        if (routeId == Guid.Empty || shipmentItemId == Guid.Empty || orderLineId == Guid.Empty)
        {
            return Result.Failure<RouteSettlementLine>(SettlementErrors.IdentifiersRequired);
        }

        if (customerDamaged < 0 || customerDamaged > split.Delivered || split.Accounted != loaded)
        {
            return Result.Failure<RouteSettlementLine>(SettlementErrors.OutcomeInconsistent);
        }

        return new RouteSettlementLine(Guid.NewGuid())
        {
            RouteId = routeId,
            ShipmentItemId = shipmentItemId,
            OrderLineId = orderLineId,
            LoadedQuantity = loaded,
            DeliveredQuantity = split.Delivered,
            CustomerDamagedQuantity = customerDamaged,
            SellableReturnQuantity = split.SellableReturn,
            DamagedReturnQuantity = split.DamagedReturn,
            RefusedQuantity = split.Refused,
            CreatedAtUtc = now
        };
    }
}
