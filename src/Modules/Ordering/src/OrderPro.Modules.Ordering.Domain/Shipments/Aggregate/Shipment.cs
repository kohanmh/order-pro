using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.RouteStops;

namespace OrderPro.Modules.Ordering.Domain.Shipments;

public sealed class Shipment : AggregateRoot<Guid>
{
    private Shipment()
    {
    }

    private Shipment(
        Guid id,
        string shipmentNumber,
        Guid orderId,
        Guid? routeStopId,
        Guid? warehouseId,
        string warehouseCode,
        Guid createdBy,
        DateTime createdAtUtc)
        : base(id)
    {
        ShipmentNumber = shipmentNumber;
        OrderId = orderId;
        RouteStopId = routeStopId;
        WarehouseId = warehouseId;
        WarehouseCode = warehouseCode;
        CreatedBy = createdBy;
        CreatedAtUtc = createdAtUtc;
    }

    public string ShipmentNumber { get; private set; } = null!;
    public Guid OrderId { get; private set; }
    public Guid? RouteStopId { get; private set; }
    public Guid? WarehouseId { get; private set; }
    public string WarehouseCode { get; private set; } = null!;
    public ShipmentStatus Status { get; private set; }
    public DateTime? PackedAtUtc { get; private set; }
    public DateTime? ShippedAtUtc { get; private set; }
    public DateTime? DeliveredAtUtc { get; private set; }
    public Guid CreatedBy { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public Order Order { get; private set; } = null!;
    public RouteStop? RouteStop { get; private set; }

    public static Result<Shipment> Create(
        string number,
        Guid orderId,
        Guid? routeStopId,
        Guid? warehouseId,
        string warehouseCode,
        Guid creatorId,
        DateTime now)
    {
        if (orderId == Guid.Empty || creatorId == Guid.Empty)
        {
            return Result.Failure<Shipment>(ShipmentErrors.IdentifiersRequired);
        }

        Result<string> shipmentNumber = OrderingText.Required(number, 60, ShipmentErrors.InvalidText);
        if (shipmentNumber.IsFailure)
        {
            return Result.Failure<Shipment>(shipmentNumber.Error);
        }

        Result<string> code = OrderingText.Required(warehouseCode, 50, ShipmentErrors.InvalidText);
        if (code.IsFailure)
        {
            return Result.Failure<Shipment>(code.Error);
        }

        return new Shipment(
            Guid.NewGuid(),
            shipmentNumber.Value.ToUpperInvariant(),
            orderId,
            routeStopId,
            warehouseId,
            code.Value.ToUpperInvariant(),
            creatorId,
            now);
    }

    public Result Pack(DateTime now, bool hasItems, bool allAllocated)
    {
        if (Status == ShipmentStatus.Packed)
        {
            return Result.Success();
        }

        if (Status != ShipmentStatus.Picking || !hasItems || !allAllocated)
        {
            return Result.Failure(ShipmentErrors.NotReadyToPack);
        }

        Status = ShipmentStatus.Packed;
        PackedAtUtc = now;
        return Result.Success();
    }

    public Result Ship(DateTime now)
    {
        if (Status == ShipmentStatus.Shipped)
        {
            return Result.Success();
        }

        if (Status is not (ShipmentStatus.Picking or ShipmentStatus.Packed))
        {
            return Result.Failure(ShipmentErrors.NotReadyToShip);
        }

        Status = ShipmentStatus.Shipped;
        ShippedAtUtc = now;
        return Result.Success();
    }

    public Result Deliver(DateTime now, bool partial)
    {
        if (Status is ShipmentStatus.Delivered or ShipmentStatus.Partial)
        {
            return Result.Success();
        }

        if (Status != ShipmentStatus.Shipped)
        {
            return Result.Failure(ShipmentErrors.NotShipped);
        }

        Status = partial ? ShipmentStatus.Partial : ShipmentStatus.Delivered;
        DeliveredAtUtc = now;
        return Result.Success();
    }

    public Result Cancel()
    {
        if (Status is not (ShipmentStatus.Picking or ShipmentStatus.Packed))
        {
            return Result.Failure(ShipmentErrors.CannotCancel);
        }

        Status = ShipmentStatus.Cancelled;
        return Result.Success();
    }
}
