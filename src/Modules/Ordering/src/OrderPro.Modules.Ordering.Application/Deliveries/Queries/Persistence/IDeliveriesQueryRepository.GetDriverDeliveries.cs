using OrderPro.Modules.Ordering.Application.Deliveries;
using OrderPro.Modules.Ordering.Application.Deliveries.Queries.GetDriverDeliveries;


namespace OrderPro.Modules.Ordering.Application.Deliveries.Queries.Persistence;

internal partial interface IDeliveriesQueryRepository
{
    Task<(IReadOnlyList<DeliveryAssignmentResponse> rows, IReadOnlyList<GetDriverDeliveriesQueryHandler.GiftRow> gifts)> GetDriverDeliveriesAsync(Guid driverId, CancellationToken cancellationToken);
}
