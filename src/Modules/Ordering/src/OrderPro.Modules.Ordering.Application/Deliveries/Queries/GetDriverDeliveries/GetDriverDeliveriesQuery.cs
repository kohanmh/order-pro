namespace OrderPro.Modules.Ordering.Application.Deliveries.Queries.GetDriverDeliveries;

public sealed record GetDriverDeliveriesQuery(
    Guid DriverId,
    string SearchTerm = "") : IQuery<IReadOnlyList<DeliveryAssignmentResponse>>;
