using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.Application.Abstractions.Ordering;

public sealed record OrderingOrderItemSnapshot(
    Guid Id,
    Guid OrderId,
    Guid ProductId,
    int Quantity,
    Guid? VendorBranchId);

public sealed record OrderingShipmentItemSnapshot(
    Guid Id,
    Guid ShipmentId,
    Guid OrderId,
    Guid OrderLineId,
    Guid? RouteStopId,
    string ShipmentStatus,
    int Quantity,
    int DeliveredQuantity,
    int DamagedQuantity,
    Guid? WarehouseId);

public sealed record OrderingRouteSnapshot(
    Guid Id,
    string Status,
    IReadOnlyList<Guid> OrderIds);

public interface IOrderingClient
{
    Task<Result<OrderingOrderItemSnapshot>> GetOrderItemAsync(
        Guid orderItemId,
        CancellationToken cancellationToken = default);

    Task<Result<OrderingShipmentItemSnapshot>> GetShipmentItemAsync(
        Guid shipmentItemId,
        CancellationToken cancellationToken = default);

    Task<Result<OrderingRouteSnapshot>> GetRouteAsync(
        Guid routeId,
        CancellationToken cancellationToken = default);
}
