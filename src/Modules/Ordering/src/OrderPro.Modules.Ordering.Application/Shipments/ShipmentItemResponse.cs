

namespace OrderPro.Modules.Ordering.Application.Shipments;

public sealed record ShipmentItemResponse(
    Guid Id,
    Guid OrderLineId,
    Guid? SubstitutionId,
    int Quantity,
    int DeliveredQuantity,
    int ShortQuantity,
    int DamagedQuantity,
    IReadOnlyList<ShipmentAllocationResponse> Allocations);
