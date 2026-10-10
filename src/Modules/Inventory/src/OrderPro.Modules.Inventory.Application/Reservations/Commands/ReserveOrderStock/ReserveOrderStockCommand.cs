using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.IntegrationEvents;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.ReserveOrderStock;

public sealed record ReserveOrderStockItem(Guid ProductId, int Quantity, Guid OrderItemId, Guid? VendorBranchId);

public sealed record ReserveOrderStockCommand(
    Guid OrderId,
    IReadOnlyList<ReserveOrderStockItem> Items) : ICommand;

internal sealed class ReserveOrderStockCommandValidator : AbstractValidator<ReserveOrderStockCommand>
{
    public ReserveOrderStockCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Items).NotEmpty();
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.ProductId).NotEmpty();
            item.RuleFor(x => x.OrderItemId).NotEmpty();
            item.RuleFor(x => x.Quantity).GreaterThan(0);
        });
    }
}

internal sealed class ReserveOrderStockCommandHandler(
    IStockRepository stocks,
    IWarehouseRepository warehouses,
    IInventoryLotRepository lots,
    IStockReservationRepository reservations,
    IStockReservationLotAllocationRepository allocations,
    IStockMovementRepository movements,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork,
    IEventBus bus) : ICommandHandler<ReserveOrderStockCommand>
{
    public async Task<Result> Handle(ReserveOrderStockCommand request, CancellationToken cancellationToken)
    {
        Result reserved = await unitOfWork.ExecuteSerializableAsync(async ct =>
        {
            DateTime now = clock.UtcNow;
            DateTime expiresAt = now.AddHours(24);
            Stock? outcomeStock = null;

            foreach (ReserveOrderStockItem item in request.Items)
            {
                string key = $"place-order-reserve:{request.OrderId:N}:{item.OrderItemId:N}";
                StockReservation? existing = await reservations.GetByIdempotencyKeyAsync(key, ct);
                if (existing is not null)
                {
                    outcomeStock ??= await stocks.GetAsync(existing.StockId, ct);
                    continue;
                }

                Result<Stock> resolved = await ResolveStockAsync(item, ct);
                if (resolved.IsFailure)
                {
                    return Result.Failure(resolved.Error);
                }

                Stock stock = resolved.Value;
                outcomeStock = stock;

                Result itemReserved = await ReserveItemAsync(
                    stock,
                    item,
                    key,
                    request.OrderId,
                    expiresAt,
                    now,
                    ct);

                if (itemReserved.IsFailure)
                {
                    return itemReserved;
                }
            }

            outcomeStock?.RecordReserved(request.OrderId);
            return Result.Success();
        },
        InventoryErrors.ConcurrencyConflict,
        InventoryErrors.IdempotencyConflict,
        cancellationToken);

        if (reserved.IsSuccess)
        {
            await bus.PublishAsync(
                new InventoryReservedIntegrationEvent(
                    Guid.NewGuid(),
                    clock.UtcNow,
                    request.OrderId),
                cancellationToken);
            return reserved;
        }

        if (reserved.Error.Type is not ErrorType.Problem and not ErrorType.NotFound)
        {
            return reserved;
        }

        return await unitOfWork.ExecuteSerializableAsync(async ct =>
        {
            Stock? stock = await FindOutcomeStockAsync(request, ct);
            if (stock is null)
            {
                await bus.PublishAsync(
                    new InventoryReservationFailedIntegrationEvent(
                        Guid.NewGuid(),
                        clock.UtcNow,
                        request.OrderId,
                        reserved.Error.Description),
                    ct);
                return Result.Success();
            }

            stock.RecordReservationFailed(request.OrderId, reserved.Error.Description);
            return Result.Success();
        },
        InventoryErrors.ConcurrencyConflict,
        InventoryErrors.IdempotencyConflict,
        cancellationToken);
    }

    private async Task<Stock?> FindOutcomeStockAsync(
        ReserveOrderStockCommand request,
        CancellationToken cancellationToken)
    {
        foreach (ReserveOrderStockItem item in request.Items)
        {
            Result<Stock> resolved = await ResolveStockAsync(item, cancellationToken);
            if (resolved.IsSuccess)
            {
                return resolved.Value;
            }
        }

        Warehouse? warehouse = await warehouses.GetFirstActiveAsync(cancellationToken);
        if (warehouse is null)
        {
            return null;
        }

        return await stocks.GetByProductWarehouseAsync(
            request.Items[0].ProductId,
            warehouse.Id,
            cancellationToken);
    }

    private async Task<Result<Stock>> ResolveStockAsync(ReserveOrderStockItem item, CancellationToken cancellationToken)
    {
        Warehouse? warehouse = item.VendorBranchId is Guid branchId && branchId != Guid.Empty
            ? await warehouses.GetActiveByVendorBranchAsync(branchId, cancellationToken)
            : await warehouses.GetFirstActiveAsync(cancellationToken);

        warehouse ??= await warehouses.GetFirstActiveAsync(cancellationToken);
        if (warehouse is null)
        {
            return Result.Failure<Stock>(StockErrors.IdentifiersRequired);
        }

        Stock? stock = await stocks.GetByProductWarehouseAsync(item.ProductId, warehouse.Id, cancellationToken);
        return stock is null || !stock.IsActive
            ? Result.Failure<Stock>(StockErrors.StockNotFound)
            : stock;
    }

    private async Task<Result> ReserveItemAsync(
        Stock stock,
        ReserveOrderStockItem item,
        string key,
        Guid orderId,
        DateTime expiresAt,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(now);
        IReadOnlyList<InventoryLot> sellable = await lots.GetSellableAsync(
            item.ProductId,
            stock.WarehouseId,
            today,
            cancellationToken);

        Result<IReadOnlyList<FefoLotAllocation>> plan = FefoAllocationPolicy.Plan(
            sellable,
            item.ProductId,
            stock.WarehouseId,
            item.Quantity,
            today);

        if (plan.IsFailure)
        {
            return plan;
        }

        Result reserveStock = stock.Reserve(item.Quantity, now);
        if (reserveStock.IsFailure)
        {
            return reserveStock;
        }

        Result<StockReservation> reservation = StockReservation.Create(
            stock,
            item.OrderItemId,
            item.Quantity,
            key,
            expiresAt,
            now);

        if (reservation.IsFailure)
        {
            return reservation;
        }

        Result<StockMovement> movement = StockMovement.Reservation(
            stock,
            item.Quantity,
            "reservation:" + key,
            orderId,
            now);

        if (movement.IsFailure)
        {
            return movement;
        }

        reservations.Insert(reservation.Value);
        foreach (FefoLotAllocation allocationItem in plan.Value)
        {
            Result reserveLot = allocationItem.Lot.Reserve(allocationItem.Quantity, today, now);
            if (reserveLot.IsFailure)
            {
                return reserveLot;
            }

            Result<StockReservationLotAllocation> allocation = StockReservationLotAllocation.Create(
                reservation.Value.Id,
                allocationItem.Lot.Id,
                allocationItem.Quantity);

            if (allocation.IsFailure)
            {
                return allocation;
            }

            allocations.Insert(allocation.Value);
        }

        movements.Insert(movement.Value);
        return Result.Success();
    }
}
