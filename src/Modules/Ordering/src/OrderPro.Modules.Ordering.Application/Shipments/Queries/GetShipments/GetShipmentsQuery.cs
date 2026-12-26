namespace OrderPro.Modules.Ordering.Application.Shipments.Queries.GetShipments;

public sealed record GetShipmentsQuery(Guid? OrderId, string? Status, string SearchTerm = "")
    : IQuery<IReadOnlyList<ShipmentResponse>>;
