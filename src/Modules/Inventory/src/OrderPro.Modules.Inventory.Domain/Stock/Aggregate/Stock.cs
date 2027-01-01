using OrderPro.Modules.Inventory.Domain.Stock.Events;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Domain.Stock;

public sealed class Stock : AggregateRoot<Guid>
{
    private Stock()
    {
    }

    private Stock(
        Guid id,
        Guid productId,
        Guid warehouseId,
        decimal onHandQuantity,
        decimal quarantinedQuantity,
        DateTime updatedAtUtc)
        : base(id)
    {
        ProductId = productId;
        WarehouseId = warehouseId;
        OnHandQuantity = onHandQuantity;
        QuarantinedQuantity = quarantinedQuantity;
        UpdatedAtUtc = updatedAtUtc;
        IsActive = true;
    }

    public Guid ProductId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public decimal OnHandQuantity { get; private set; }
    public decimal ReservedQuantity { get; private set; }
    public decimal DistributorReservedQuantity { get; private set; }
    public decimal QuarantinedQuantity { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public bool IsActive { get; private set; } = true;
    public byte[] RowVersion { get; private set; } = [];

    public Warehouse Warehouse { get; private set; } = null!;
    public decimal AvailableQuantity => Math.Max(0, OnHandQuantity - ReservedQuantity - QuarantinedQuantity);

    public void RecordReserved(Guid orderId) => Raise(new InventoryReservedDomainEvent(orderId));

    public void RecordReservationFailed(Guid orderId, string reason) =>
        Raise(new InventoryReservationFailedDomainEvent(orderId, reason));

    public void RecordReleased(Guid orderId) => Raise(new InventoryReleasedDomainEvent(orderId));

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

        return new Stock(
            Guid.NewGuid(),
            productId,
            warehouseId,
            onHandQuantity.Value,
            quarantinedQuantity.Value,
            now);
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

        decimal nextReserved = InventoryQuantity.Money(ReservedQuantity - amount.Value);
        if (nextReserved < DistributorReservedQuantity)
        {
            return Result.Failure(StockErrors.DistributorReservationProtected);
        }

        ReservedQuantity = nextReserved;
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

        decimal nextReserved = InventoryQuantity.Money(ReservedQuantity - amount.Value);
        if (nextReserved < DistributorReservedQuantity)
        {
            return Result.Failure(StockErrors.DistributorReservationProtected);
        }

        ReservedQuantity = nextReserved;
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

    public Result ChangeQuarantine(decimal delta, DateTime now)
    {
        if (delta == 0)
        {
            return Result.Success();
        }

        decimal next = InventoryQuantity.Money(QuarantinedQuantity + delta);
        if (next < 0)
        {
            return Result.Failure(StockErrors.QuarantineExceedsOnHand);
        }

        if (next > OnHandQuantity || ReservedQuantity + next > OnHandQuantity)
        {
            return Result.Failure(StockErrors.AllocationBroken);
        }

        QuarantinedQuantity = next;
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
