using OrderPro.BuildingBlocks.Application.Composition;
using OrderPro.Modules.Ordering.Application.Abstractions.Identity;
using MediatR;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminOrderItem;
using OrderPro.Modules.Ordering.Application.Methods;
using OrderPro.Modules.Ordering.Application.Methods.Queries.GetOrderMethods;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetVisitOrderSummaries;
using OrderPro.Modules.Ordering.Application.Routing;
using OrderPro.Modules.Ordering.Application.Routing.Queries.GetDeliveryRoute;
using OrderPro.Modules.Ordering.Application.Shipments.Queries.GetShipmentItem;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Ordering.Application.PublicApi;

[ModulePublicApi(typeof(IOrderingApi))]
[ModulePublicApi(typeof(IOrderingMethodsApi), typeof(IOrderingApi))]
[ModulePublicApi(typeof(IOrderingFulfillmentLookupApi), typeof(IOrderingApi))]
[ModulePublicApi(typeof(IOrderingVisitOrdersApi), typeof(IOrderingApi))]
internal sealed class OrderingApi(ISender sender, ILogger<OrderingApi> logger, IOrderingCaller? caller = null) : IOrderingApi
{
    public async Task<Result<IReadOnlyList<Guid>>> GetActiveMethodIdsAsync(
        string kind, CancellationToken cancellationToken = default)
    {
        if (caller?.CanReadOrders != true)
        {
            return Result.Failure<IReadOnlyList<Guid>>(Error.Forbidden("Ordering.Forbidden", "Order access required."));
        }

        Result<IReadOnlyList<OrderMethodResponse>> result = await sender.Send(
            new GetOrderMethodsQuery(kind, ActiveOnly: true), cancellationToken);
        return result.IsSuccess
            ? Result.Success<IReadOnlyList<Guid>>([.. result.Value.Select(method => method.Id)])
            : Result.Failure<IReadOnlyList<Guid>>(result.Error);
    }

    public Task<IReadOnlyDictionary<Guid, string>> GetPaymentMethodNamesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default) =>
        GetNamesAsync("payment", ids, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, string>> GetDeliveryMethodNamesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default) =>
        GetNamesAsync("delivery", ids, cancellationToken);

    public async Task<Result<OrderingOrderItemLookup>> GetOrderItemAsync(
        Guid orderItemId,
        CancellationToken cancellationToken = default)
    {
        Result<AdminOrderItemResponse> result = await sender.Send(
            new GetAdminOrderItemQuery(orderItemId),
            cancellationToken);
        if (result.IsFailure)
        {
            LogFailure(nameof(GetOrderItemAsync), result.Error);
            return Result.Failure<OrderingOrderItemLookup>(result.Error);
        }

        AdminOrderItemResponse item = result.Value;
        return new OrderingOrderItemLookup(
            item.Id,
            item.OrderId,
            item.ProductId,
            item.Quantity,
            item.VendorBranchId);
    }

    public async Task<Result<OrderingShipmentItemLookup>> GetShipmentItemAsync(
        Guid shipmentItemId,
        CancellationToken cancellationToken = default)
    {
        Result<ShipmentItemLookupResponse> result = await sender.Send(
            new GetShipmentItemQuery(shipmentItemId),
            cancellationToken);
        if (result.IsFailure)
        {
            LogFailure(nameof(GetShipmentItemAsync), result.Error);
            return Result.Failure<OrderingShipmentItemLookup>(result.Error);
        }

        ShipmentItemLookupResponse item = result.Value;
        return new OrderingShipmentItemLookup(
            item.Id,
            item.ShipmentId,
            item.OrderId,
            item.OrderLineId,
            item.RouteStopId,
            item.ShipmentStatus,
            item.Quantity,
            item.DeliveredQuantity,
            item.DamagedQuantity,
            item.WarehouseId);
    }

    public async Task<Result<OrderingRouteLookup>> GetRouteAsync(
        Guid routeId,
        CancellationToken cancellationToken = default)
    {
        Result<DeliveryRouteResponse> result = await sender.Send(
            new GetDeliveryRouteQuery(routeId, string.Empty),
            cancellationToken);
        if (result.IsFailure)
        {
            LogFailure(nameof(GetRouteAsync), result.Error);
            return Result.Failure<OrderingRouteLookup>(result.Error);
        }

        DeliveryRouteResponse route = result.Value;
        Guid[] orderIds =
        [
            .. route.Stops
                .Select(stop => stop.OrderId)
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];

        return new OrderingRouteLookup(route.Id, route.Status, orderIds);
    }

    public async Task<IReadOnlyList<OrderingVisitOrderSummary>> GetVisitOrderSummariesAsync(
        Guid visitId,
        Guid? createdByUserId = null,
        CancellationToken cancellationToken = default)
    {
        if (visitId == Guid.Empty)
        {
            return [];
        }

        Result<IReadOnlyList<VisitOrderSummaryResponse>> result = await sender.Send(
            new GetVisitOrderSummariesQuery(visitId, createdByUserId),
            cancellationToken);
        if (result.IsFailure)
        {
            LogFailure(nameof(GetVisitOrderSummariesAsync), result.Error);
            return [];
        }

        return
        [
            .. result.Value.Select(item => new OrderingVisitOrderSummary(
                item.Id,
                item.CreatedAtUtc,
                item.TotalMinorUnits,
                item.Currency))
        ];
    }

    private async Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync(
        string kind,
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken)
    {
        Guid[] distinct = [.. ids.Where(id => id != Guid.Empty).Distinct()];
        if (distinct.Length == 0)
        {
            return new Dictionary<Guid, string>();
        }

        Result<IReadOnlyList<OrderMethodResponse>> result = await sender.Send(
            new GetOrderMethodsQuery(kind, ActiveOnly: false),
            cancellationToken);
        if (result.IsFailure)
        {
            LogFailure($"Get{kind}MethodNamesAsync", result.Error);
            return new Dictionary<Guid, string>();
        }

        HashSet<Guid> wanted = [.. distinct];
        return result.Value
            .Where(item => wanted.Contains(item.Id))
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First().Name ?? string.Empty);
    }

    private void LogFailure(string operation, Error error)
    {
        if (logger.IsEnabled(LogLevel.Error))
        {
            logger.LogError(
                "OrderingApi {Operation} failed: {ErrorCode} - {ErrorMessage}",
                operation,
                error.Code,
                error.Description);
        }
    }
}
