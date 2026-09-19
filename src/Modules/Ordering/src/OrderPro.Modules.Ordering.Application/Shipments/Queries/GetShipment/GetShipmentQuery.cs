using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Shipments;

namespace OrderPro.Modules.Ordering.Application.Shipments.Queries.GetShipment;

public sealed record GetShipmentQuery(Guid ShipmentId) : IQuery<ShipmentResponse>;
