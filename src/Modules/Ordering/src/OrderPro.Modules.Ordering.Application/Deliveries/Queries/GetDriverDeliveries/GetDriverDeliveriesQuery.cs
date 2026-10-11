using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Deliveries.Queries.GetDriverDeliveries;

public sealed record GetDriverDeliveriesQuery(
    Guid DriverId) : IQuery<IReadOnlyList<DeliveryAssignmentResponse>>;
