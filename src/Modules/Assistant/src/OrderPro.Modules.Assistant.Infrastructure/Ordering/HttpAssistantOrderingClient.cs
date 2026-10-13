using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Ordering;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Infrastructure.Ordering;

internal sealed class HttpAssistantOrderingClient(HttpClient httpClient) : IAssistantOrderingClient
{
    public Task<Result<string>> GetCartAsync(string bearer, Guid storeId, CancellationToken cancellationToken) =>
        SendAsync(HttpMethod.Get, $"v1/ordering/carts/current?storeId={storeId}", bearer, null, cancellationToken);

    public Task<Result<string>> AddToCartAsync(
        string bearer,
        Guid storeId,
        Guid productId,
        decimal quantity,
        CancellationToken cancellationToken) =>
        SendAsync(
            HttpMethod.Post,
            "v1/ordering/carts/items",
            bearer,
            JsonSerializer.Serialize(new { storeId, productId, quantity }),
            cancellationToken);

    public Task<Result<string>> RemoveFromCartAsync(
        string bearer,
        Guid storeId,
        Guid productId,
        CancellationToken cancellationToken) =>
        SendAsync(
            HttpMethod.Delete,
            $"v1/ordering/carts/items/{productId}?storeId={storeId}",
            bearer,
            null,
            cancellationToken);

    public Task<Result<string>> GetRecentOrdersAsync(
        string bearer,
        Guid customerId,
        Guid storeId,
        int limit,
        CancellationToken cancellationToken) =>
        SendAsync(
            HttpMethod.Get,
            $"v1/ordering/orders?customerId={customerId}&storeId={storeId}&pageSize={Math.Clamp(limit, 1, 20)}",
            bearer,
            null,
            cancellationToken);

    private async Task<Result<string>> SendAsync(
        HttpMethod method,
        string path,
        string bearer,
        string? body,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        }

        using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
        string payload = await response.Content.ReadAsStringAsync(cancellationToken);
        return response.IsSuccessStatusCode
            ? payload
            : Result.Failure<string>(AssistantErrors.ToolDenied);
    }
}
