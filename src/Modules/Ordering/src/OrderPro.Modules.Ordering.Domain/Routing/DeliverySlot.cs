using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Domain.Routing;

public sealed class DeliverySlot : Entity
{
    private DeliverySlot()
    {
    }

    public Guid Id { get; private set; }
    public Guid VendorBranchId { get; private set; }
    public DateOnly ServiceDate { get; private set; }
    public TimeOnly StartsAt { get; private set; }
    public TimeOnly EndsAt { get; private set; }
    public int CapacityOrders { get; private set; }
    public int ReservedOrders { get; private set; }
    public bool IsActive { get; private set; } = true;
    public byte[] RowVersion { get; private set; } = [];
    public int RemainingCapacity => Math.Max(0, CapacityOrders - ReservedOrders);

    public static Result<DeliverySlot> Create(
        Guid vendorBranchId,
        DateOnly date,
        TimeOnly starts,
        TimeOnly ends,
        int capacity)
    {
        if (vendorBranchId == Guid.Empty)
        {
            return Result.Failure<DeliverySlot>(RoutingErrors.SlotIdentifiersRequired);
        }

        if (ends <= starts)
        {
            return Result.Failure<DeliverySlot>(RoutingErrors.InvalidWindow);
        }

        if (capacity <= 0)
        {
            return Result.Failure<DeliverySlot>(RoutingErrors.InvalidCapacity);
        }

        return new DeliverySlot
        {
            Id = Guid.NewGuid(),
            VendorBranchId = vendorBranchId,
            ServiceDate = date,
            StartsAt = starts,
            EndsAt = ends,
            CapacityOrders = capacity
        };
    }

    public Result Reserve()
    {
        if (!IsActive || ReservedOrders >= CapacityOrders)
        {
            return Result.Failure(RoutingErrors.SlotFull);
        }

        ReservedOrders++;
        return Result.Success();
    }

    public Result Release()
    {
        if (ReservedOrders == 0)
        {
            return Result.Failure(RoutingErrors.SlotHasNoReservation);
        }

        ReservedOrders--;
        return Result.Success();
    }

    public Result UpdateCapacity(int capacity)
    {
        if (capacity <= 0 || capacity < ReservedOrders)
        {
            return Result.Failure(RoutingErrors.CapacityBelowReserved);
        }

        CapacityOrders = capacity;
        return Result.Success();
    }

    public void Archive() => IsActive = false;
}
