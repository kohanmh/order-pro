

namespace OrderPro.Modules.Ordering.Application.Routing;

internal sealed record DeliverySlotRow(
    Guid Id,
    Guid VendorBranchId,
    DateTime ServiceDate,
    TimeSpan StartsAt,
    TimeSpan EndsAt,
    int CapacityOrders,
    int ReservedOrders,
    bool IsActive,
    byte[] RowVersion);
