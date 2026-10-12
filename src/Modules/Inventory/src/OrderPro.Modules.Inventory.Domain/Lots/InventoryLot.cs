using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Domain.Lots;

public enum InventoryLotStatus
{
    Active,
    Quarantine,
    Expired,
    Recalled
}

public static class InventoryLotErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("InventoryLots.IdentifiersRequired", "Lot identifiers are required");

    public static readonly Error InvalidLotNumber =
        Error.Problem("InventoryLots.InvalidLotNumber", "Lot number is invalid");

    public static readonly Error ExpiryBeforeManufacture =
        Error.Problem("InventoryLots.ExpiryBeforeManufacture", "Expiry cannot precede manufacture date");

    public static readonly Error InvalidQuantity =
        Error.Problem("InventoryLots.InvalidQuantity", "Lot quantity is invalid");

    public static readonly Error InvalidCost =
        Error.Problem("InventoryLots.InvalidCost", "Unit cost cannot be negative");

    public static readonly Error TextTooLong =
        Error.Problem("InventoryLots.TextTooLong", "Text is too long");

    public static readonly Error InsufficientLotStock =
        Error.Problem("InventoryLots.InsufficientLotStock", "insufficient_lot_stock");

    public static readonly Error InsufficientSellable =
        Error.Problem("InventoryLots.InsufficientSellable", "insufficient_sellable_lot_stock");

    public static readonly Error ReleaseExceedsReserved =
        Error.Problem("InventoryLots.ReleaseExceedsReserved", "lot_release_exceeds_reserved");

    public static readonly Error CommitExceedsReserved =
        Error.Problem("InventoryLots.CommitExceedsReserved", "lot_commit_exceeds_reserved");

    public static readonly Error CountBelowReserved =
        Error.Problem("InventoryLots.CountBelowReserved", "count_below_reserved_quantity");

    public static readonly Error ActorRequired =
        Error.Problem("InventoryLots.ActorRequired", "Actor is required");

    public static readonly Error FefoScopeRequired =
        Error.Problem("InventoryLots.FefoScopeRequired", "FEFO scope identifiers are required");

    public static Error NotFound(Guid lotId) =>
        Error.NotFound("InventoryLots.NotFound", $"The lot with the identifier {lotId} was not found");

    public static readonly Error NotQuarantined =
        Error.Problem("InventoryLots.NotQuarantined", "lot_not_quarantined");

    public static readonly Error InvalidStatus =
        Error.Problem("InventoryLots.InvalidStatus", "Lot status is invalid.");

    public static readonly Error StockMissing =
        Error.NotFound("InventoryLots.StockMissing", "Aggregate stock for the lot was not found.");

    public static readonly Error InspectionRequired =
        Error.Problem("InventoryLots.InspectionRequired", "quality_inspection_reference_required");

    public static readonly Error InspectionNotSellable =
        Error.Problem("InventoryLots.InspectionNotSellable", "quality_inspection_must_be_sellable");

    public static readonly Error ExpiredCannotRelease =
        Error.Problem("InventoryLots.ExpiredCannotRelease", "expired_lot_cannot_be_released");

    public static readonly Error QuarantineBalanceMismatch =
        Error.Problem("InventoryLots.QuarantineBalanceMismatch", "aggregate_quarantine_does_not_cover_lot");
}

public sealed class InventoryLot : Entity
{
    private InventoryLot()
    {
    }

    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public string LotNumber { get; private set; } = string.Empty;
    public DateOnly? ManufacturedAt { get; private set; }
    public DateOnly? ExpiresAt { get; private set; }
    public DateTime ReceivedAtUtc { get; private set; }
    public decimal Quantity { get; private set; }
    public decimal ReservedQuantity { get; private set; }
    public decimal UnitCost { get; private set; }
    public InventoryLotStatus Status { get; private set; } = InventoryLotStatus.Active;
    public string SupplierReference { get; private set; } = string.Empty;
    public string QuarantineReason { get; private set; } = string.Empty;
    public Guid? QualityReleasedBy { get; private set; }
    public DateTime? QualityReleasedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public Warehouse Warehouse { get; private set; } = null!;
    public decimal AvailableQuantity => Math.Max(0, Quantity - ReservedQuantity);

    public bool IsSellable(DateOnly today) =>
        Status == InventoryLotStatus.Active && (!ExpiresAt.HasValue || ExpiresAt >= today);

    public static Result<InventoryLot> Create(
        Guid productId,
        Guid warehouseId,
        string number,
        DateOnly? manufacturedAt,
        DateOnly? expiresAt,
        decimal quantity,
        decimal unitCost,
        string supplierReference,
        DateTime now)
    {
        if (productId == Guid.Empty || warehouseId == Guid.Empty)
        {
            return Result.Failure<InventoryLot>(InventoryLotErrors.IdentifiersRequired);
        }

        Result<string> lotNumber = InventoryText.Required(number, 100, InventoryLotErrors.InvalidLotNumber);
        if (lotNumber.IsFailure)
        {
            return Result.Failure<InventoryLot>(lotNumber.Error);
        }

        if (manufacturedAt.HasValue && expiresAt.HasValue && expiresAt < manufacturedAt)
        {
            return Result.Failure<InventoryLot>(InventoryLotErrors.ExpiryBeforeManufacture);
        }

        Result<decimal> qty = InventoryQuantity.NonNegative(quantity, InventoryLotErrors.InvalidQuantity);
        if (qty.IsFailure)
        {
            return Result.Failure<InventoryLot>(qty.Error);
        }

        if (unitCost < 0)
        {
            return Result.Failure<InventoryLot>(InventoryLotErrors.InvalidCost);
        }

        Result<string> supplier = InventoryText.Optional(supplierReference, 100, InventoryLotErrors.TextTooLong);
        if (supplier.IsFailure)
        {
            return Result.Failure<InventoryLot>(supplier.Error);
        }

        return new InventoryLot
        {
            Id = Guid.NewGuid(),
            ProductId = productId,
            WarehouseId = warehouseId,
            LotNumber = lotNumber.Value,
            ManufacturedAt = manufacturedAt,
            ExpiresAt = expiresAt,
            Quantity = qty.Value,
            UnitCost = InventoryQuantity.Money(unitCost),
            SupplierReference = supplier.Value,
            ReceivedAtUtc = now,
            UpdatedAtUtc = now
        };
    }

    public Result Receive(decimal quantity, DateTime now)
    {
        Result<decimal> amount = InventoryQuantity.Positive(quantity, InventoryLotErrors.InvalidQuantity);
        if (amount.IsFailure)
        {
            return amount;
        }

        Quantity = InventoryQuantity.Money(Quantity + amount.Value);
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result Dispatch(decimal quantity, DateTime now)
    {
        Result<decimal> amount = InventoryQuantity.Positive(quantity, InventoryLotErrors.InvalidQuantity);
        if (amount.IsFailure)
        {
            return amount;
        }

        if (amount.Value > AvailableQuantity)
        {
            return Result.Failure(InventoryLotErrors.InsufficientLotStock);
        }

        Quantity = InventoryQuantity.Money(Quantity - amount.Value);
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result Reserve(decimal quantity, DateOnly today, DateTime now)
    {
        Result<decimal> amount = InventoryQuantity.Positive(quantity, InventoryLotErrors.InvalidQuantity);
        if (amount.IsFailure)
        {
            return amount;
        }

        if (!IsSellable(today) || amount.Value > AvailableQuantity)
        {
            return Result.Failure(InventoryLotErrors.InsufficientSellable);
        }

        ReservedQuantity = InventoryQuantity.Money(ReservedQuantity + amount.Value);
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result Release(decimal quantity, DateTime now)
    {
        Result<decimal> amount = InventoryQuantity.Positive(quantity, InventoryLotErrors.InvalidQuantity);
        if (amount.IsFailure)
        {
            return amount;
        }

        if (amount.Value > ReservedQuantity)
        {
            return Result.Failure(InventoryLotErrors.ReleaseExceedsReserved);
        }

        ReservedQuantity = InventoryQuantity.Money(ReservedQuantity - amount.Value);
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result Commit(decimal quantity, DateTime now)
    {
        Result<decimal> amount = InventoryQuantity.Positive(quantity, InventoryLotErrors.InvalidQuantity);
        if (amount.IsFailure)
        {
            return amount;
        }

        if (amount.Value > ReservedQuantity || amount.Value > Quantity)
        {
            return Result.Failure(InventoryLotErrors.CommitExceedsReserved);
        }

        ReservedQuantity = InventoryQuantity.Money(ReservedQuantity - amount.Value);
        Quantity = InventoryQuantity.Money(Quantity - amount.Value);
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result ReverseCommit(decimal quantity, DateTime now) => Receive(quantity, now);

    public Result<decimal> Reconcile(decimal countedQuantity, DateTime now)
    {
        Result<decimal> counted = InventoryQuantity.NonNegative(countedQuantity, InventoryLotErrors.InvalidQuantity);
        if (counted.IsFailure)
        {
            return Result.Failure<decimal>(counted.Error);
        }

        if (counted.Value < ReservedQuantity)
        {
            return Result.Failure<decimal>(InventoryLotErrors.CountBelowReserved);
        }

        decimal variance = InventoryQuantity.Money(counted.Value - Quantity);
        Quantity = counted.Value;
        UpdatedAtUtc = now;
        return variance;
    }

    public static bool ContributesToAggregateQuarantine(InventoryLotStatus status) =>
        status != InventoryLotStatus.Active;

    public static decimal AggregateQuarantineDelta(
        InventoryLotStatus from,
        InventoryLotStatus to,
        decimal quantity)
    {
        bool fromQuarantine = ContributesToAggregateQuarantine(from);
        bool toQuarantine = ContributesToAggregateQuarantine(to);
        if (fromQuarantine == toQuarantine)
        {
            return 0;
        }

        return InventoryQuantity.Money(toQuarantine ? quantity : -quantity);
    }

    public Result SetQualityState(InventoryLotStatus status, string reason, Guid actor, DateTime now)
    {
        if (actor == Guid.Empty)
        {
            return Result.Failure(InventoryLotErrors.ActorRequired);
        }

        if (Status == status)
        {
            return Result.Success();
        }

        Result<string> quarantineReason = InventoryText.Optional(reason, 255, InventoryLotErrors.TextTooLong);
        if (quarantineReason.IsFailure)
        {
            return quarantineReason;
        }

        Status = status;
        QuarantineReason = quarantineReason.Value;
        if (status == InventoryLotStatus.Active)
        {
            QualityReleasedBy = actor;
            QualityReleasedAtUtc = now;
        }

        UpdatedAtUtc = now;
        return Result.Success();
    }
}

public sealed record FefoLotAllocation(InventoryLot Lot, decimal Quantity);

public static class FefoAllocationPolicy
{
    public static Result<IReadOnlyList<FefoLotAllocation>> Plan(
        IEnumerable<InventoryLot> source,
        Guid productId,
        Guid warehouseId,
        decimal quantity,
        DateOnly today)
    {
        if (productId == Guid.Empty || warehouseId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<FefoLotAllocation>>(InventoryLotErrors.FefoScopeRequired);
        }

        Result<decimal> amount = InventoryQuantity.Positive(quantity, InventoryLotErrors.InvalidQuantity);
        if (amount.IsFailure)
        {
            return Result.Failure<IReadOnlyList<FefoLotAllocation>>(amount.Error);
        }

        decimal remaining = amount.Value;
        var result = new List<FefoLotAllocation>();
        IEnumerable<InventoryLot> lots = source
            .Where(x => x.ProductId == productId
                && x.WarehouseId == warehouseId
                && x.IsSellable(today)
                && x.AvailableQuantity > 0)
            .OrderBy(x => x.ExpiresAt.HasValue ? 0 : 1)
            .ThenBy(x => x.ExpiresAt)
            .ThenBy(x => x.ReceivedAtUtc)
            .ThenBy(x => x.Id);

        foreach (InventoryLot lot in lots)
        {
            decimal take = Math.Min(remaining, lot.AvailableQuantity);
            if (take <= 0)
            {
                continue;
            }

            result.Add(new FefoLotAllocation(lot, take));
            remaining = InventoryQuantity.Money(remaining - take);
            if (remaining == 0)
            {
                break;
            }
        }

        if (remaining > 0)
        {
            return Result.Failure<IReadOnlyList<FefoLotAllocation>>(InventoryLotErrors.InsufficientSellable);
        }

        return result;
    }
}
