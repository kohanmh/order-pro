using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.Domain.Stock;

public sealed class StockReservation : Entity
{
    private StockReservation()
    {
    }

    public Guid Id { get; private set; }
    public Guid StockId { get; private set; }
    public Guid OrderItemId { get; private set; }
    public decimal Quantity { get; private set; }
    public string IdempotencyKey { get; private set; } = string.Empty;
    public string Status { get; private set; } = "active";
    public DateTime ExpiresAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public static Result<StockReservation> Create(
        Stock stock,
        Guid orderItemId,
        decimal quantity,
        string key,
        DateTime expiresAt,
        DateTime now)
    {
        Result<decimal> amount = InventoryQuantity.Positive(quantity, StockErrors.InvalidQuantity);
        if (amount.IsFailure)
        {
            return Result.Failure<StockReservation>(amount.Error);
        }

        if (expiresAt <= now)
        {
            return Result.Failure<StockReservation>(StockErrors.ReservationExpiryInvalid);
        }

        Result<string> idempotencyKey = InventoryText.Required(key, 160, StockErrors.InvalidIdempotencyKey);
        if (idempotencyKey.IsFailure)
        {
            return Result.Failure<StockReservation>(idempotencyKey.Error);
        }

        return new StockReservation
        {
            Id = Guid.NewGuid(),
            StockId = stock.Id,
            OrderItemId = orderItemId,
            Quantity = amount.Value,
            IdempotencyKey = idempotencyKey.Value,
            ExpiresAtUtc = expiresAt,
            CreatedAtUtc = now
        };
    }

    public Result Commit()
    {
        if (Status == "committed")
        {
            return Result.Success();
        }

        if (Status != "active")
        {
            return Result.Failure(StockErrors.ReservationNotActive);
        }

        Status = "committed";
        return Result.Success();
    }

    public Result Release(bool expired = false)
    {
        string next = expired ? "expired" : "released";
        if (Status == next)
        {
            return Result.Success();
        }

        if (Status != "active")
        {
            return Result.Failure(StockErrors.ReservationNotActive);
        }

        Status = next;
        return Result.Success();
    }

    public Result ReverseCommit()
    {
        if (Status == "reversed")
        {
            return Result.Success();
        }

        if (Status != "committed")
        {
            return Result.Failure(StockErrors.ReservationNotCommitted);
        }

        Status = "reversed";
        return Result.Success();
    }
}

public sealed class StockReservationLotAllocation : Entity
{
    private StockReservationLotAllocation()
    {
    }

    public Guid Id { get; private set; }
    public Guid ReservationId { get; private set; }
    public Guid LotId { get; private set; }
    public decimal Quantity { get; private set; }
    public string Status { get; private set; } = "active";
    public byte[] RowVersion { get; private set; } = [];

    public static Result<StockReservationLotAllocation> Create(Guid reservationId, Guid lotId, decimal quantity)
    {
        if (reservationId == Guid.Empty || lotId == Guid.Empty)
        {
            return Result.Failure<StockReservationLotAllocation>(StockErrors.IdentifiersRequired);
        }

        Result<decimal> amount = InventoryQuantity.Positive(quantity, StockErrors.InvalidQuantity);
        if (amount.IsFailure)
        {
            return Result.Failure<StockReservationLotAllocation>(amount.Error);
        }

        return new StockReservationLotAllocation
        {
            Id = Guid.NewGuid(),
            ReservationId = reservationId,
            LotId = lotId,
            Quantity = amount.Value
        };
    }

    public Result Commit()
    {
        if (Status == "committed")
        {
            return Result.Success();
        }

        if (Status != "active")
        {
            return Result.Failure(StockErrors.LotAllocationNotActive);
        }

        Status = "committed";
        return Result.Success();
    }

    public Result Release(bool expired = false)
    {
        string next = expired ? "expired" : "released";
        if (Status == next)
        {
            return Result.Success();
        }

        if (Status != "active")
        {
            return Result.Failure(StockErrors.LotAllocationNotActive);
        }

        Status = next;
        return Result.Success();
    }

    public Result Reverse()
    {
        if (Status == "reversed")
        {
            return Result.Success();
        }

        if (Status != "committed")
        {
            return Result.Failure(StockErrors.LotAllocationNotCommitted);
        }

        Status = "reversed";
        return Result.Success();
    }
}
