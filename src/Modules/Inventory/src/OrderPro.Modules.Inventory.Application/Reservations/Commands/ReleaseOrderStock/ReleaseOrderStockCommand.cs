using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.ReleaseOrderStock;

public sealed record ReleaseOrderStockCommand(
    Guid OrderId,
    IReadOnlyList<Guid> OrderItemIds) : ICommand;

internal sealed class ReleaseOrderStockCommandValidator : AbstractValidator<ReleaseOrderStockCommand>
{
    public ReleaseOrderStockCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.OrderItemIds).NotNull();
    }
}

internal sealed class ReleaseOrderStockCommandHandler(
    IStockRepository stocks,
    IInventoryLotRepository lots,
    IStockReservationRepository reservations,
    IStockReservationLotAllocationRepository allocations,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<ReleaseOrderStockCommand>
{
    public Task<Result> Handle(ReleaseOrderStockCommand request, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(async ct =>
        {
            DateTime now = clock.UtcNow;
            Stock? outcomeStock = null;

            foreach (Guid orderItemId in request.OrderItemIds.Distinct())
            {
                IReadOnlyList<StockReservation> rows = await reservations.GetActiveByOrderItemAsync(orderItemId, ct);
                foreach (StockReservation reservation in rows)
                {
                    Stock? stock = await stocks.GetAsync(reservation.StockId, ct);
                    if (stock is null)
                    {
                        return Result.Failure(StockErrors.NotFound(reservation.StockId));
                    }

                    Result stockResult = stock.Release(reservation.Quantity, now);
                    if (stockResult.IsFailure)
                    {
                        return stockResult;
                    }

                    Result reservationResult = reservation.Release();
                    if (reservationResult.IsFailure)
                    {
                        return reservationResult;
                    }

                    IReadOnlyList<StockReservationLotAllocation> allocationRows =
                        await allocations.GetByReservationAsync(reservation.Id, ct);
                    if (allocationRows.Count > 0
                        && allocationRows.Sum(x => x.Quantity) != reservation.Quantity)
                    {
                        return Result.Failure(StockErrors.ReservationLotAllocationIncomplete);
                    }

                    foreach (StockReservationLotAllocation allocation in allocationRows)
                    {
                        InventoryLot? lot = await lots.GetAsync(allocation.LotId, ct);
                        if (lot is null)
                        {
                            return Result.Failure(InventoryLotErrors.NotFound(allocation.LotId));
                        }

                        Result lotResult = lot.Release(allocation.Quantity, now);
                        if (lotResult.IsFailure)
                        {
                            return lotResult;
                        }

                        Result allocationResult = allocation.Release();
                        if (allocationResult.IsFailure)
                        {
                            return allocationResult;
                        }
                    }

                    outcomeStock = stock;
                }
            }

            if (outcomeStock is null && request.OrderItemIds.Count > 0)
            {
                string key = $"place-order-reserve:{request.OrderId:N}:{request.OrderItemIds[0]:N}";
                StockReservation? existing = await reservations.GetByIdempotencyKeyAsync(key, ct);
                if (existing is not null)
                {
                    outcomeStock = await stocks.GetAsync(existing.StockId, ct);
                }
            }

            outcomeStock?.RecordReleased(request.OrderId);
            return Result.Success();
        },
        InventoryErrors.ConcurrencyConflict,
        InventoryErrors.IdempotencyConflict,
        cancellationToken);
}
