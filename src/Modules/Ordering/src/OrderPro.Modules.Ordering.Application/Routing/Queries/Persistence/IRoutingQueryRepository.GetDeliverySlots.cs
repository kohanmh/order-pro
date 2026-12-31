using OrderPro.Modules.Ordering.Application.Routing;
using OrderPro.Modules.Ordering.Application.Routing.Queries.GetDeliverySlots;

namespace OrderPro.Modules.Ordering.Application.Routing.Queries.Persistence;

internal partial interface IRoutingQueryRepository
{
    Task<IReadOnlyList<DeliverySlotRow>> GetDeliverySlotsAsync(DateTime? from, DateTime? to, CancellationToken cancellationToken);
}
