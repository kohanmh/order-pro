using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.Domain.Stock;

public sealed class StockReservationLotAllocation : AggregateRoot
{
    private StockReservationLotAllocation()
    {
    }

    private StockReservationLotAllocation(Guid id, Guid reservationId, Guid lotId, decimal quantity)
        : base(id)
    {
        ReservationId = reservationId;
        LotId = lotId;
        Quantity = quantity;
    }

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

        return new StockReservationLotAllocation(Guid.NewGuid(), reservationId, lotId, amount.Value);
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
