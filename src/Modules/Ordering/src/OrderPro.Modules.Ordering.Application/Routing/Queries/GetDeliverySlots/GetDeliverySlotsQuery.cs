using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Queries.GetDeliverySlots;

public sealed record GetDeliverySlotsQuery(
    DateOnly? ServiceDate,
    Guid? VendorBranchId) : IQuery<IReadOnlyList<DeliverySlotResponse>>;
