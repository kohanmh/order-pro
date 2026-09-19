using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Shipments;

namespace OrderPro.Modules.Ordering.Application.Shipments.Queries.GetShipments;

public sealed record GetShipmentsQuery(Guid? OrderId, string? Status) : IQuery<IReadOnlyList<ShipmentResponse>>;
