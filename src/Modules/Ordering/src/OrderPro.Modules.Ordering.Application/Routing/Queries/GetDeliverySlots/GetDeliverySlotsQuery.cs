using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain.ValueObjects;

namespace OrderPro.Modules.Ordering.Application.Routing.Queries.GetDeliverySlots;

public sealed record GetDeliverySlotsQuery(
    string? Period,
    PersianDate? From,
    PersianDate? To,
    string SearchTerm,
    string AccessToken) : IQuery<IReadOnlyList<DeliverySlotResponse>>;
