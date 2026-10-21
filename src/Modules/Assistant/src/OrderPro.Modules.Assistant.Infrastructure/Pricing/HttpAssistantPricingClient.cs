using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Application.Abstractions.Pricing;
using OrderPro.Modules.Assistant.Infrastructure.Json;

namespace OrderPro.Modules.Assistant.Infrastructure.Pricing;

internal sealed class AssistantPricingOptions
{
    public const string SectionName = "Assistant:Pricing";
    public string? BaseUrl { get; init; }
}

internal sealed class HttpAssistantPricingClient(HttpClient httpClient) : IAssistantPricingClient
{
    public async Task<IReadOnlyList<AssistantProductHit>> ApplyOffersAsync(
        string bearer,
        Guid customerId,
        Guid storeId,
        IReadOnlyList<AssistantProductHit> products,
        CancellationToken cancellationToken)
    {
        if (products.Count == 0)
        {
            return products;
        }

        var lines = products
            .Select(item => new { productId = item.ProductId, quantity = 1 })
            .ToArray();
        string body = JsonSerializer.Serialize(
            new { customerId, storeId, lines },
            AssistantJson.Web);
        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/pricing/product-offers/resolve");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return AssistantOfferMerger.WithSkipReason(products, $"pricing_http_{(int)response.StatusCode}");
        }

        string payload = await response.Content.ReadAsStringAsync(cancellationToken);
        try
        {
            return AssistantOfferMerger.Merge(products, payload);
        }
        catch (JsonException)
        {
            return AssistantOfferMerger.WithSkipReason(products, "pricing_parse_failed");
        }
    }
}
