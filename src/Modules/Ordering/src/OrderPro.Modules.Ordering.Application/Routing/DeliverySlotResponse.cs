namespace OrderPro.Modules.Ordering.Application.Routing;

public sealed record DeliverySlotResponse(
    Guid Id,
    Guid VendorBranchId,
    DateOnly ServiceDate,
    TimeOnly StartsAt,
    TimeOnly EndsAt,
    int CapacityOrders,
    int ReservedOrders,
    int RemainingCapacity,
    bool IsActive,
    string RowVersion,
    bool Replayed);
