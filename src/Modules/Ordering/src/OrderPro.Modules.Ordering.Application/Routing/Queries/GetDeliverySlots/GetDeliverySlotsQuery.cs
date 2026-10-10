using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain.ValueObjects;

namespace OrderPro.Modules.Ordering.Application.Routing.Queries.GetDeliverySlots;

public sealed record GetDeliverySlotsQuery(
    PersianDate? ServiceDate,
    Guid? VendorBranchId,
    string AccessToken) : IQuery<IReadOnlyList<DeliverySlotResponse>>;
