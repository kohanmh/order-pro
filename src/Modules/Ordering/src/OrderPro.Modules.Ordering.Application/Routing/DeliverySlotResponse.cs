

namespace OrderPro.Modules.Ordering.Application.Routing;

public sealed record DeliverySlotVendorBranchRef(Guid Id, string Name);

public sealed record DeliverySlotResponse(
    Guid Id,
    DeliverySlotVendorBranchRef VendorBranch,
    DateOnly ServiceDate,
    string ServiceDatePersian,
    TimeOnly StartsAt,
    TimeOnly EndsAt,
    int CapacityOrders,
    int ReservedOrders,
    int RemainingCapacity,
    bool IsActive,
    string RowVersion,
    bool Replayed);
