using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.PublicApi;

public interface IOrderingApi
{
    Task<Result<IReadOnlyList<Guid>>> GetActiveMethodIdsAsync(
        string kind, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    /// <summary>
    /// In-process payment method name lookup (same catalog as HTTP GET /ordering/admin/methods/payment).
    /// Failures return an empty map so callers can soft-fail display fields.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, string>> GetPaymentMethodNamesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());

    /// <summary>
    /// In-process delivery method name lookup (same catalog as HTTP GET /ordering/admin/methods/delivery).
    /// Failures return an empty map so callers can soft-fail display fields.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, string>> GetDeliveryMethodNamesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());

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

    /// <summary>
    /// In-process batch of order summaries for a FieldSales visit.
    /// Ownership stays in Ordering; callers must not query [ordering] tables.
    /// </summary>
    Task<IReadOnlyList<OrderingVisitOrderSummary>> GetVisitOrderSummariesAsync(
        Guid visitId,
        Guid? createdByUserId = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<OrderingVisitOrderSummary>>([]);
}
