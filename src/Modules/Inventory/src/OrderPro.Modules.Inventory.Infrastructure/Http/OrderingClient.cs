using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Ordering;
using OrderPro.Modules.Inventory.Domain;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Infrastructure.Http;

internal sealed class OrderingClient(HttpClient httpClient) : IOrderingClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<Result<OrderingOrderItemSnapshot>> GetOrderItemAsync(
        Guid orderItemId,
        CancellationToken cancellationToken = default) =>
        GetAsync<OrderingOrderItemSnapshot>(
            $"v1/ordering/admin/order-items/{orderItemId:D}",
            cancellationToken);

    public Task<Result<OrderingShipmentItemSnapshot>> GetShipmentItemAsync(
        Guid shipmentItemId,
        CancellationToken cancellationToken = default) =>
        GetAsync<OrderingShipmentItemSnapshot>(
            $"v1/ordering/admin/shipment-items/{shipmentItemId:D}",
            cancellationToken);

    public async Task<Result<OrderingRouteSnapshot>> GetRouteAsync(
        Guid routeId,
        CancellationToken cancellationToken = default)
    {
        Result<RouteWire> loaded = await GetAsync<RouteWire>(
            $"v1/ordering/admin/routing/routes/{routeId:D}",
            cancellationToken);
        if (loaded.IsFailure)
        {
            return Result.Failure<OrderingRouteSnapshot>(loaded.Error);
        }

        Guid[] orderIds = [.. (loaded.Value.Stops ?? [])
            .Select(stop => stop.OrderId)
            .Where(id => id != Guid.Empty)
            .Distinct()];

        return new OrderingRouteSnapshot(loaded.Value.Id, loaded.Value.Status ?? string.Empty, orderIds);
    }

    private async Task<Result<T>> GetAsync<T>(string path, CancellationToken cancellationToken)
        where T : class
    {
        if (httpClient.BaseAddress is null)
        {
            return Result.Failure<T>(StockErrors.OrderingUnavailable);
        }

        try
        {
            using HttpResponseMessage response = await httpClient.GetAsync(path, cancellationToken);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return Result.Failure<T>(InventoryErrors.SnapshotNotFound);
            }

            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<T>(StockErrors.OrderingUnavailable);
            }

            T? body = await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken);
            return body is null
                ? Result.Failure<T>(StockErrors.OrderingUnavailable)
                : body;
        }
        catch (HttpRequestException)
        {
            return Result.Failure<T>(StockErrors.OrderingUnavailable);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<T>(StockErrors.OrderingUnavailable);
        }
    }

    private sealed record RouteWire(Guid Id, string? Status, IReadOnlyList<StopWire>? Stops);

    private sealed record StopWire(Guid OrderId);
}
