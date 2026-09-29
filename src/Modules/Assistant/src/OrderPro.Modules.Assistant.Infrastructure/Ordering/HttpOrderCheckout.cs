using System.Net.Http.Headers;
using System.Text;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Ordering;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Infrastructure.Ordering;

internal sealed class HttpOrderCheckout(HttpClient httpClient) : IOrderCheckout
{
    public Task<Result<string>> PreviewAsync(Guid cartId, string bearer, string bodyJson, CancellationToken cancellationToken) =>
        PostAsync($"v1/ordering/carts/{cartId}/checkout/preview", bearer, bodyJson, cancellationToken);

    public Task<Result<string>> ConfirmAsync(Guid cartId, string bearer, string bodyJson, CancellationToken cancellationToken) =>
        PostAsync($"v1/ordering/carts/{cartId}/checkout", bearer, bodyJson, cancellationToken);

    private async Task<Result<string>> PostAsync(string path, string bearer, string bodyJson, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        request.Content = new StringContent(string.IsNullOrWhiteSpace(bodyJson) ? "{}" : bodyJson, Encoding.UTF8, "application/json");
        using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
        string payload = await response.Content.ReadAsStringAsync(cancellationToken);
        return response.IsSuccessStatusCode
            ? payload
            : Result.Failure<string>(AssistantErrors.CheckoutFailed);
    }
}
