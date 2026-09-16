using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Deliveries;

namespace OrderPro.Modules.Ordering.Application.Deliveries.Queries.GetDriverDeliveries;

public sealed record GetDriverDeliveriesQuery(Guid DriverId) : IQuery<IReadOnlyList<DeliveryAssignmentResponse>>;
