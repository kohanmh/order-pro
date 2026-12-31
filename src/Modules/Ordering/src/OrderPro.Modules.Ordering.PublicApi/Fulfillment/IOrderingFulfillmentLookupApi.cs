using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.PublicApi;

public interface IOrderingFulfillmentLookupApi
{
    /// <summary>
    /// In-process order-item lookup (same as HTTP GET /ordering/admin/order-items/{id}).
    /// </summary>
    Task<Result<OrderingOrderItemLookup>> GetOrderItemAsync(
        Guid orderItemId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<OrderingOrderItemLookup>(
            Error.Problem("Ordering.OrderItemUnavailable", "Order item lookup is not available.")));

    /// <summary>
    /// In-process shipment-item lookup (same as HTTP GET /ordering/admin/shipment-items/{id}).
    /// </summary>
    Task<Result<OrderingShipmentItemLookup>> GetShipmentItemAsync(
        Guid shipmentItemId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<OrderingShipmentItemLookup>(
            Error.Problem("Ordering.ShipmentItemUnavailable", "Shipment item lookup is not available.")));

    /// <summary>
    /// In-process delivery-route lookup (same as HTTP GET /ordering/admin/routing/routes/{id}).
    /// Returns route status and distinct stop order ids.
    /// </summary>
    Task<Result<OrderingRouteLookup>> GetRouteAsync(
        Guid routeId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<OrderingRouteLookup>(
            Error.Problem("Ordering.RouteUnavailable", "Route lookup is not available.")));

}
