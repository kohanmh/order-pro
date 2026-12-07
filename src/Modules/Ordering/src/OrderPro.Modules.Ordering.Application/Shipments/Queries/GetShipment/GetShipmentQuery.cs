namespace OrderPro.Modules.Ordering.Application.Shipments.Queries.GetShipment;

public sealed record GetShipmentQuery(Guid ShipmentId) : IQuery<ShipmentResponse>;
