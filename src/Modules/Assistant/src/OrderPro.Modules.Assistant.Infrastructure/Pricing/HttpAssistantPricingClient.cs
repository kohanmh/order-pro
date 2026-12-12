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
        ResultPayload payload = await PostResolveAsync(bearer, customerId, storeId, lines, cancellationToken);
        if (!payload.Success)
        {
            return AssistantOfferMerger.WithSkipReason(products, payload.SkipReason ?? "pricing_unavailable");
        }

        try
        {
            return AssistantOfferMerger.Merge(products, payload.Json!);
        }
        catch (JsonException)
        {
            return AssistantOfferMerger.WithSkipReason(products, "pricing_parse_failed");
        }
    }

    public async Task<IReadOnlyList<AssistantResolvedOffer>> ResolveOffersAsync(
        string bearer,
        Guid customerId,
        Guid storeId,
        IReadOnlyList<(Guid ProductId, int Quantity)> lines,
        CancellationToken cancellationToken)
    {
        if (lines.Count == 0)
        {
            return [];
        }

        var bodyLines = lines
            .Select(line => new { productId = line.ProductId, quantity = line.Quantity })
            .ToArray();
        ResultPayload payload = await PostResolveAsync(bearer, customerId, storeId, bodyLines, cancellationToken);
        if (!payload.Success)
        {
            return [.. lines.Select(line => new AssistantResolvedOffer(
                line.ProductId,
                line.Quantity,
                null,
                null,
                payload.SkipReason ?? "pricing_unavailable"))];
        }

        try
        {
            return AssistantOfferMerger.ParseResolved(payload.Json!, lines);
        }
        catch (JsonException)
        {
            return [.. lines.Select(line => new AssistantResolvedOffer(
                line.ProductId,
                line.Quantity,
                null,
                null,
                "pricing_parse_failed"))];
        }
    }

    private async Task<ResultPayload> PostResolveAsync(
        string bearer,
        Guid customerId,
        Guid storeId,
        object lines,
        CancellationToken cancellationToken)
    {
        string body = JsonSerializer.Serialize(
            new { customerId, storeId, lines },
            AssistantJson.Web);
        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/pricing/product-offers/resolve");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return new ResultPayload(false, null, $"pricing_http_{(int)response.StatusCode}");
        }

        string json = await response.Content.ReadAsStringAsync(cancellationToken);
        return new ResultPayload(true, json, null);
    }

    private sealed record ResultPayload(bool Success, string? Json, string? SkipReason);
}
