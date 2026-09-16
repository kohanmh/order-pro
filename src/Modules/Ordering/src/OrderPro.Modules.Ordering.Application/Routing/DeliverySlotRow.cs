namespace OrderPro.Modules.Ordering.Application.Routing;

internal sealed record DeliverySlotRow(
    Guid Id,
    Guid VendorBranchId,
    DateOnly ServiceDate,
    TimeOnly StartsAt,
    TimeOnly EndsAt,
    int CapacityOrders,
    int ReservedOrders,
    bool IsActive,
    byte[] RowVersion);
