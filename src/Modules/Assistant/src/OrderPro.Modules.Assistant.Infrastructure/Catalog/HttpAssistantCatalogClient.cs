using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Infrastructure.Json;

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
            $"v1/catalog/products/search?q={q}&limit={Math.Clamp(limit, 1, 24)}&customerId={customerId}&storeId={storeId}";
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyList<AssistantProductHit>>(AssistantErrors.ToolDenied);
        }

        string json = await response.Content.ReadAsStringAsync(cancellationToken);
        try
        {
            return Result.Success(AssistantCatalogHits.Parse(json, limit));
        }
        catch (JsonException)
        {
            return Result.Success<IReadOnlyList<AssistantProductHit>>([]);
        }
    }

    public async Task<Result<IReadOnlyDictionary<Guid, AssistantProductPackaging>>> GetPackagingAsync(
        string bearer,
        Guid customerId,
        Guid storeId,
        IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct().Take(24)];
        if (ids.Length == 0)
        {
            return Result.Success<IReadOnlyDictionary<Guid, AssistantProductPackaging>>(
                new Dictionary<Guid, AssistantProductPackaging>());
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"v1/catalog/products/by-ids?customerId={customerId}&storeId={storeId}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        request.Content = new StringContent(
            JsonSerializer.Serialize(new { productIds = ids }, AssistantJson.Web),
            Encoding.UTF8,
            "application/json");
        using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyDictionary<Guid, AssistantProductPackaging>>(AssistantErrors.ToolDenied);
        }

        string json = await response.Content.ReadAsStringAsync(cancellationToken);
        try
        {
            return Result.Success(AssistantCatalogHits.ParsePackaging(json));
        }
        catch (JsonException)
        {
            return Result.Failure<IReadOnlyDictionary<Guid, AssistantProductPackaging>>(AssistantErrors.Invalid);
        }
    }
}
