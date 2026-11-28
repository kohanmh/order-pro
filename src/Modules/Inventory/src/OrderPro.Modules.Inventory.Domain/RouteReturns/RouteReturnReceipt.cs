using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Domain.RouteReturns;

public sealed class RouteReturnReceipt : AggregateRoot
{
    private RouteReturnReceipt()
    {
    }

    private RouteReturnReceipt(
        Guid id,
        Guid routeId,
        Guid shipmentItemId,
        Guid reservationId,
        Guid originalLotId,
        decimal sellableQuantity,
        decimal damagedQuantity,
        string idempotencyKey,
        string requestFingerprint,
        Guid actorId,
        DateTime createdAtUtc)
        : base(id)
    {
        RouteId = routeId;
        ShipmentItemId = shipmentItemId;
        ReservationId = reservationId;
        OriginalLotId = originalLotId;
        SellableQuantity = sellableQuantity;
        DamagedQuantity = damagedQuantity;
        IdempotencyKey = idempotencyKey;
        RequestFingerprint = requestFingerprint;
        ActorId = actorId;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid RouteId { get; private set; }
    public Guid ShipmentItemId { get; private set; }
    public Guid ReservationId { get; private set; }
    public Guid OriginalLotId { get; private set; }
    public decimal SellableQuantity { get; private set; }
    public decimal DamagedQuantity { get; private set; }
    public string IdempotencyKey { get; private set; } = string.Empty;
    public string RequestFingerprint { get; private set; } = string.Empty;
    public Guid ActorId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public StockReservation Reservation { get; private set; } = null!;
    public InventoryLot OriginalLot { get; private set; } = null!;

    public static Result<RouteReturnReceipt> Record(
        Guid routeId,
        Guid shipmentItemId,
        Guid reservationId,
        Guid originalLotId,
        decimal sellable,
        decimal damaged,
        string key,
        string fingerprint,
        Guid actorId,
        DateTime now)
    {
        if (routeId == Guid.Empty
            || shipmentItemId == Guid.Empty
            || reservationId == Guid.Empty
            || originalLotId == Guid.Empty
            || actorId == Guid.Empty)
        {
            return Result.Failure<RouteReturnReceipt>(RouteReturnErrors.IdentifiersRequired);
        }

        if (sellable < 0 || damaged < 0 || sellable + damaged <= 0)
        {
            return Result.Failure<RouteReturnReceipt>(RouteReturnErrors.InvalidQuantity);
        }

        Result<string> idempotencyKey = InventoryText.Required(key, 160, RouteReturnErrors.InvalidText);
        if (idempotencyKey.IsFailure)
        {
            return Result.Failure<RouteReturnReceipt>(idempotencyKey.Error);
        }

        Result<string> requestFingerprint = InventoryText.Required(fingerprint, 64, RouteReturnErrors.InvalidText);
        if (requestFingerprint.IsFailure)
        {
            return Result.Failure<RouteReturnReceipt>(requestFingerprint.Error);
        }

        return new RouteReturnReceipt(
            Guid.NewGuid(),
            routeId,
            shipmentItemId,
            reservationId,
            originalLotId,
            InventoryQuantity.Money(sellable),
            InventoryQuantity.Money(damaged),
            idempotencyKey.Value,
            requestFingerprint.Value,
            actorId,
            now);
    }
}
