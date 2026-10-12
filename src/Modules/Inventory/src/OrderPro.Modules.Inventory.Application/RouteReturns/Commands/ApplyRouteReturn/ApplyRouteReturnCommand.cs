using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Application.Abstractions.Ordering;
using OrderPro.Modules.Inventory.Domain;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.RouteReturns;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.RouteReturns.Commands.ApplyRouteReturn;

public sealed record RouteReturnReceiptResponse(
    Guid Id,
    Guid RouteId,
    Guid ShipmentItemId,
    Guid ReservationId,
    Guid OriginalLotId,
    decimal SellableQuantity,
    decimal DamagedQuantity,
    bool Replayed);

public sealed record ApplyRouteReturnCommand(
    Guid ActorUserId,
    Guid RouteId,
    Guid ShipmentItemId,
    Guid ReservationId,
    string LotNumberSnapshot,
    decimal SellableQuantity,
    decimal DamagedQuantity,
    string IdempotencyKey) : ICommand<RouteReturnReceiptResponse>;

internal sealed class ApplyRouteReturnCommandValidator : AbstractValidator<ApplyRouteReturnCommand>
{
    public ApplyRouteReturnCommandValidator()
    {
        RuleFor(x => x.ActorUserId).NotEmpty();
        RuleFor(x => x.RouteId).NotEmpty();
        RuleFor(x => x.ShipmentItemId).NotEmpty();
        RuleFor(x => x.ReservationId).NotEmpty();
        RuleFor(x => x.LotNumberSnapshot).NotEmpty().MaximumLength(100);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(140);
        RuleFor(x => x.SellableQuantity).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DamagedQuantity).GreaterThanOrEqualTo(0);
    }
}

internal sealed class ApplyRouteReturnCommandHandler(
    IStockRepository stocks,
    IInventoryLotRepository lots,
    IStockReservationRepository reservations,
    IStockReservationLotAllocationRepository allocations,
    IStockMovementRepository movements,
    IRouteReturnReceiptRepository receipts,
    IOrderingClient ordering,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<ApplyRouteReturnCommand, RouteReturnReceiptResponse>
{
    public Task<Result<RouteReturnReceiptResponse>> Handle(
        ApplyRouteReturnCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(async ct =>
        {
            if (request.SellableQuantity + request.DamagedQuantity <= 0)
            {
                return Result.Failure<RouteReturnReceiptResponse>(RouteReturnErrors.InvalidQuantity);
            }

            string key = request.IdempotencyKey.Trim();
            string lotNumber = request.LotNumberSnapshot.Trim();
            string fingerprint = IdempotencyFingerprint.Compute(
                request.RouteId,
                request.ShipmentItemId,
                request.ReservationId,
                lotNumber,
                request.SellableQuantity,
                request.DamagedQuantity);

            RouteReturnReceipt? prior = await receipts.GetByIdempotencyKeyAsync(key, ct);
            if (prior is not null)
            {
                if (prior.RequestFingerprint != fingerprint)
                {
                    return Result.Failure<RouteReturnReceiptResponse>(InventoryErrors.IdempotencyConflict);
                }

                return Map(prior, true);
            }

            Result<OrderingShipmentItemSnapshot> shipmentItem =
                await ordering.GetShipmentItemAsync(request.ShipmentItemId, ct);
            if (shipmentItem.IsFailure)
            {
                return Result.Failure<RouteReturnReceiptResponse>(
                    shipmentItem.Error.Code == InventoryErrors.SnapshotNotFound.Code
                        ? RouteReturnErrors.ShipmentItemNotFound
                        : shipmentItem.Error);
            }

            Result<OrderingRouteSnapshot> route = await ordering.GetRouteAsync(request.RouteId, ct);
            if (route.IsFailure)
            {
                return Result.Failure<RouteReturnReceiptResponse>(
                    route.Error.Code == InventoryErrors.SnapshotNotFound.Code
                        ? RouteReturnErrors.RouteNotFound
                        : route.Error);
            }

            if (!route.Value.OrderIds.Contains(shipmentItem.Value.OrderId))
            {
                return Result.Failure<RouteReturnReceiptResponse>(RouteReturnErrors.RouteShipmentMismatch);
            }

            bool delivered = shipmentItem.Value.DeliveredQuantity > 0
                || string.Equals(shipmentItem.Value.ShipmentStatus, "Delivered", StringComparison.OrdinalIgnoreCase);
            if (!delivered)
            {
                return Result.Failure<RouteReturnReceiptResponse>(RouteReturnErrors.NotDelivered);
            }

            StockReservation? reservation = await reservations.GetAsync(request.ReservationId, ct);
            if (reservation is null)
            {
                return Result.Failure<RouteReturnReceiptResponse>(StockErrors.ReservationNotFound(request.ReservationId));
            }

            if (reservation.Status != "committed")
            {
                return Result.Failure<RouteReturnReceiptResponse>(RouteReturnErrors.RequiresCommittedReservation);
            }

            if (reservation.OrderItemId != shipmentItem.Value.OrderLineId)
            {
                return Result.Failure<RouteReturnReceiptResponse>(RouteReturnErrors.ReservationOrderMismatch);
            }

            IReadOnlyList<StockReservationLotAllocation> allocationRows =
                await allocations.GetByReservationAsync(reservation.Id, ct);
            var matches = new List<(StockReservationLotAllocation Allocation, InventoryLot Lot)>();
            foreach (StockReservationLotAllocation allocation in allocationRows.Where(x => x.Status == "committed"))
            {
                InventoryLot? lot = await lots.GetAsync(allocation.LotId, ct);
                if (lot is not null && lot.LotNumber == lotNumber)
                {
                    matches.Add((allocation, lot));
                }
            }

            if (matches.Count != 1)
            {
                return Result.Failure<RouteReturnReceiptResponse>(RouteReturnErrors.OriginalLotNotFound);
            }

            (StockReservationLotAllocation sourceAllocation, InventoryLot sourceLot) = matches[0];
            decimal alreadyReturned = await receipts.GetReturnedQuantityAsync(reservation.Id, sourceLot.Id, ct);
            decimal quantity = decimal.Round(request.SellableQuantity + request.DamagedQuantity, 2, MidpointRounding.AwayFromZero);
            if (alreadyReturned + quantity > sourceAllocation.Quantity)
            {
                return Result.Failure<RouteReturnReceiptResponse>(RouteReturnErrors.ExceedsAllocation);
            }

            Stock? stock = await stocks.GetAsync(reservation.StockId, ct);
            if (stock is null)
            {
                return Result.Failure<RouteReturnReceiptResponse>(StockErrors.NotFound(reservation.StockId));
            }

            if (stock.ProductId != sourceLot.ProductId || stock.WarehouseId != sourceLot.WarehouseId)
            {
                return Result.Failure<RouteReturnReceiptResponse>(RouteReturnErrors.StockLotMismatch);
            }

            DateTime now = clock.UtcNow;
            Result receive = stock.ReceiveRouteReturn(request.SellableQuantity, request.DamagedQuantity, now);
            if (receive.IsFailure)
            {
                return Result.Failure<RouteReturnReceiptResponse>(receive.Error);
            }

            if (request.SellableQuantity > 0)
            {
                Result reverse = sourceLot.ReverseCommit(request.SellableQuantity, now);
                if (reverse.IsFailure)
                {
                    return Result.Failure<RouteReturnReceiptResponse>(reverse.Error);
                }
            }

            if (request.DamagedQuantity > 0)
            {
                string damagedLotNumber = DamagedLotNumber(sourceLot.LotNumber);
                InventoryLot? damagedLot = await lots.GetByIdentityAsync(
                    sourceLot.WarehouseId, sourceLot.ProductId, damagedLotNumber, ct);
                if (damagedLot is null)
                {
                    Result<InventoryLot> created = InventoryLot.Create(
                        sourceLot.ProductId,
                        sourceLot.WarehouseId,
                        damagedLotNumber,
                        sourceLot.ManufacturedAt,
                        sourceLot.ExpiresAt,
                        0,
                        sourceLot.UnitCost,
                        sourceLot.SupplierReference,
                        now);

                    if (created.IsFailure)
                    {
                        return Result.Failure<RouteReturnReceiptResponse>(created.Error);
                    }

                    damagedLot = created.Value;
                    lots.Insert(damagedLot);
                }
                else if (damagedLot.Status != InventoryLotStatus.Quarantine)
                {
                    return Result.Failure<RouteReturnReceiptResponse>(RouteReturnErrors.DamagedLotNotQuarantined);
                }

                Result damagedReceive = damagedLot.Receive(request.DamagedQuantity, now);
                if (damagedReceive.IsFailure)
                {
                    return Result.Failure<RouteReturnReceiptResponse>(damagedReceive.Error);
                }

                Result quarantine = damagedLot.SetQualityState(
                    InventoryLotStatus.Quarantine,
                    "Damaged during route settlement",
                    request.ActorUserId,
                    now);
                if (quarantine.IsFailure)
                {
                    return Result.Failure<RouteReturnReceiptResponse>(quarantine.Error);
                }
            }

            if (request.SellableQuantity > 0)
            {
                Result<StockMovement> good = StockMovement.Create(
                    stock, request.SellableQuantity, "route_settlement", "route-return-good:" + key, request.RouteId, now);
                if (good.IsFailure)
                {
                    return Result.Failure<RouteReturnReceiptResponse>(good.Error);
                }

                movements.Insert(good.Value);
            }

            if (request.DamagedQuantity > 0)
            {
                Result<StockMovement> damaged = StockMovement.Create(
                    stock, request.DamagedQuantity, "route_settlement_damaged", "route-return-damaged:" + key, request.RouteId, now);
                if (damaged.IsFailure)
                {
                    return Result.Failure<RouteReturnReceiptResponse>(damaged.Error);
                }

                movements.Insert(damaged.Value);
            }

            Result<RouteReturnReceipt> receipt = RouteReturnReceipt.Record(
                request.RouteId,
                request.ShipmentItemId,
                reservation.Id,
                sourceLot.Id,
                request.SellableQuantity,
                request.DamagedQuantity,
                key,
                fingerprint,
                request.ActorUserId,
                now);

            if (receipt.IsFailure)
            {
                return Result.Failure<RouteReturnReceiptResponse>(receipt.Error);
            }

            receipts.Insert(receipt.Value);
            return Map(receipt.Value, false);
        },
        InventoryErrors.ConcurrencyConflict,
        InventoryErrors.IdempotencyConflict,
        cancellationToken);

    private static string DamagedLotNumber(string original)
    {
        const string suffix = "-DMG";
        return original.Length + suffix.Length <= 100
            ? original + suffix
            : original[..(100 - suffix.Length)] + suffix;
    }

    private static RouteReturnReceiptResponse Map(RouteReturnReceipt receipt, bool replayed) =>
        new(
            receipt.Id,
            receipt.RouteId,
            receipt.ShipmentItemId,
            receipt.ReservationId,
            receipt.OriginalLotId,
            receipt.SellableQuantity,
            receipt.DamagedQuantity,
            replayed);
}
