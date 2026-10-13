using System.Net.Http.Headers;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Infrastructure.Catalog;

internal sealed class AssistantCatalogOptions
{
    public const string SectionName = "Assistant:Catalog";
    public string? BaseUrl { get; init; }
}

internal sealed class HttpAssistantCatalogClient(HttpClient httpClient) : IAssistantCatalogClient
{
    public async Task<Result<IReadOnlyList<AssistantProductHit>>> SearchAsync(
        string bearer,
        Guid customerId,
        Guid storeId,
        string query,
        int limit,
        CancellationToken cancellationToken)
    {
        string q = Uri.EscapeDataString(query ?? string.Empty);
        string path =
            $"v1/catalog/products/search?q={q}&pageSize={Math.Clamp(limit, 1, 24)}&customerId={customerId}&storeId={storeId}";
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyList<AssistantProductHit>>(AssistantErrors.ToolDenied);
        }

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        JsonElement root = document.RootElement;
        JsonElement items = ResolveItems(root);
        var hits = new List<AssistantProductHit>();
        if (items.ValueKind != JsonValueKind.Array)
        {
            return hits;
        }

        foreach (JsonElement item in items.EnumerateArray().Take(Math.Clamp(limit, 1, 24)))
        {
            Guid id = ResolveProductId(item);
            if (id == Guid.Empty)
            {
                continue;
            }

            hits.Add(new AssistantProductHit(
                id,
                ResolveName(item),
                ResolveBrand(item),
                ResolvePrice(item),
                ResolveInStock(item)));
        }

        return hits;
    }

    private static JsonElement ResolveItems(JsonElement root)
    {
        if (root.TryGetProperty("items", out JsonElement direct))
        {
            return direct;
        }

        if (root.TryGetProperty("data", out JsonElement data) && data.TryGetProperty("items", out JsonElement nested))
        {
            return nested;
        }

        return root;
    }

    private static Guid ResolveProductId(JsonElement item)
    {
        if (item.TryGetProperty("id", out JsonElement idNode) && idNode.TryGetGuid(out Guid parsed))
        {
            return parsed;
        }

        if (item.TryGetProperty("productId", out JsonElement pid) && pid.TryGetGuid(out Guid productId))
        {
            return productId;
        }

        return Guid.Empty;
    }

    private static string ResolveName(JsonElement item) =>
        item.TryGetProperty("name", out JsonElement name) ? name.GetString() ?? string.Empty : string.Empty;

    private static string? ResolveBrand(JsonElement item)
    {
        if (item.TryGetProperty("brandName", out JsonElement brand))
        {
            return brand.GetString();
        }

        if (item.TryGetProperty("brand", out JsonElement brand2))
        {
            return brand2.GetString();
        }

        return null;
    }

    private static decimal? ResolvePrice(JsonElement item) =>
        item.TryGetProperty("price", out JsonElement price) && price.TryGetDecimal(out decimal amount)
            ? amount
            : null;

    private static bool ResolveInStock(JsonElement item) =>
        !item.TryGetProperty("inStock", out JsonElement stock) || stock.ValueKind != JsonValueKind.False;
}
