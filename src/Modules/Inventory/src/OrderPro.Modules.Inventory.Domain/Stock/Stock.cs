using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Domain.Stock;

public static class StockErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("Stocks.IdentifiersRequired", "Product and warehouse identifiers are required");

    public static readonly Error InvalidQuantity =
        Error.Problem("Stocks.InvalidQuantity", "Quantity is invalid");

    public static readonly Error QuarantineExceedsOnHand =
        Error.Problem("Stocks.QuarantineExceedsOnHand", "Quarantine cannot exceed on-hand stock");

    public static readonly Error InsufficientAvailable =
        Error.Problem("Stocks.InsufficientAvailable", "insufficient_available_stock");

    public static readonly Error ReleaseExceedsReserved =
        Error.Problem("Stocks.ReleaseExceedsReserved", "release_exceeds_reserved");

    public static readonly Error CommitExceedsReserved =
        Error.Problem("Stocks.CommitExceedsReserved", "commit_exceeds_reserved");

    public static readonly Error AllocationBroken =
        Error.Problem("Stocks.AllocationBroken", "stock_change_breaks_allocation");

    public static readonly Error InvalidRouteReturn =
        Error.Problem("Stocks.InvalidRouteReturn", "Route return quantities are invalid");

    public static readonly Error ActiveReservations =
        Error.Problem("Stocks.ActiveReservations", "stock_has_active_reservations");

    public static readonly Error InvalidIdempotencyKey =
        Error.Problem("Stocks.InvalidIdempotencyKey", "Idempotency key is required and limited to 180 characters");

    public static readonly Error ReservationExpiryInvalid =
        Error.Problem("StockReservations.ExpiryInvalid", "Reservation expiry must be in the future");

    public static readonly Error ReservationNotActive =
        Error.Problem("StockReservations.NotActive", "reservation_not_active");

    public static readonly Error ReservationNotCommitted =
        Error.Problem("StockReservations.NotCommitted", "reservation_not_committed");

    public static readonly Error LotAllocationNotActive =
        Error.Problem("StockReservationLotAllocations.NotActive", "lot_allocation_not_active");

    public static readonly Error LotAllocationNotCommitted =
        Error.Problem("StockReservationLotAllocations.NotCommitted", "lot_allocation_not_committed");
}

public sealed class Stock : Entity
{
    private Stock()
    {
    }

    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public decimal OnHandQuantity { get; private set; }
    public decimal ReservedQuantity { get; private set; }
    public decimal QuarantinedQuantity { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public bool IsActive { get; private set; } = true;
    public byte[] RowVersion { get; private set; } = [];

    public Warehouse Warehouse { get; private set; } = null!;
    public decimal AvailableQuantity => Math.Max(0, OnHandQuantity - ReservedQuantity - QuarantinedQuantity);

    public static Result<Stock> Create(Guid productId, Guid warehouseId, decimal onHand, decimal quarantined, DateTime now)
    {
        if (productId == Guid.Empty || warehouseId == Guid.Empty)
        {
            return Result.Failure<Stock>(StockErrors.IdentifiersRequired);
        }

        Result<decimal> onHandQuantity = InventoryQuantity.NonNegative(onHand, StockErrors.InvalidQuantity);
        if (onHandQuantity.IsFailure)
        {
            return Result.Failure<Stock>(onHandQuantity.Error);
        }

        Result<decimal> quarantinedQuantity = InventoryQuantity.NonNegative(quarantined, StockErrors.InvalidQuantity);
        if (quarantinedQuantity.IsFailure)
        {
            return Result.Failure<Stock>(quarantinedQuantity.Error);
        }

        if (quarantinedQuantity.Value > onHandQuantity.Value)
        {
            return Result.Failure<Stock>(StockErrors.QuarantineExceedsOnHand);
        }

        return new Stock
        {
            Id = Guid.NewGuid(),
            ProductId = productId,
            WarehouseId = warehouseId,
            OnHandQuantity = onHandQuantity.Value,
            QuarantinedQuantity = quarantinedQuantity.Value,
            UpdatedAtUtc = now,
            IsActive = true
        };
    }

    public Result Reserve(decimal quantity, DateTime now)
    {
        Result<decimal> amount = InventoryQuantity.Positive(quantity, StockErrors.InvalidQuantity);
        if (amount.IsFailure)
        {
            return amount;
        }

        if (amount.Value > AvailableQuantity)
        {
            return Result.Failure(StockErrors.InsufficientAvailable);
        }

        ReservedQuantity = InventoryQuantity.Money(ReservedQuantity + amount.Value);
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result Release(decimal quantity, DateTime now)
    {
        Result<decimal> amount = InventoryQuantity.Positive(quantity, StockErrors.InvalidQuantity);
        if (amount.IsFailure)
        {
            return amount;
        }

        if (amount.Value > ReservedQuantity)
        {
            return Result.Failure(StockErrors.ReleaseExceedsReserved);
        }

        ReservedQuantity = InventoryQuantity.Money(ReservedQuantity - amount.Value);
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result Commit(decimal quantity, DateTime now)
    {
        Result<decimal> amount = InventoryQuantity.Positive(quantity, StockErrors.InvalidQuantity);
        if (amount.IsFailure)
        {
            return amount;
        }

        if (amount.Value > ReservedQuantity || amount.Value > OnHandQuantity)
        {
            return Result.Failure(StockErrors.CommitExceedsReserved);
        }

        ReservedQuantity = InventoryQuantity.Money(ReservedQuantity - amount.Value);
        OnHandQuantity = InventoryQuantity.Money(OnHandQuantity - amount.Value);
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result ChangeOnHand(decimal delta, DateTime now)
    {
        decimal next = InventoryQuantity.Money(OnHandQuantity + delta);
        if (next < ReservedQuantity + QuarantinedQuantity)
        {
            return Result.Failure(StockErrors.AllocationBroken);
        }

        OnHandQuantity = next;
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result ReceiveRouteReturn(decimal sellable, decimal damaged, DateTime now)
    {
        if (sellable < 0 || damaged < 0 || sellable + damaged <= 0)
        {
            return Result.Failure(StockErrors.InvalidRouteReturn);
        }

        OnHandQuantity = InventoryQuantity.Money(OnHandQuantity + sellable + damaged);
        QuarantinedQuantity = InventoryQuantity.Money(QuarantinedQuantity + damaged);
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result<decimal> DecrementAvailable(decimal requested, DateTime now)
    {
        Result<decimal> amount = InventoryQuantity.Positive(requested, StockErrors.InvalidQuantity);
        if (amount.IsFailure)
        {
            return Result.Failure<decimal>(amount.Error);
        }

        decimal consumed = Math.Min(amount.Value, AvailableQuantity);
        OnHandQuantity = InventoryQuantity.Money(OnHandQuantity - consumed);
        UpdatedAtUtc = now;
        return InventoryQuantity.Money(amount.Value - consumed);
    }

    public Result Archive()
    {
        if (ReservedQuantity > 0)
        {
            return Result.Failure(StockErrors.ActiveReservations);
        }

        IsActive = false;
        return Result.Success();
    }
}
